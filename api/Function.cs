using System.Text.Json;
using System.Text.Json.Serialization;
using Amazon.Lambda.APIGatewayEvents;
using Amazon.Lambda.Core;
using AgendaApi.Aniversariantes;

[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace AgendaApi;

/// <summary>
/// Handler do painel de aniversariantes.
///
/// Handler cru em vez de Minimal API: sobrou uma unica rota e cada request paga
/// cold start. Hospedar ASP.NET Core aqui adicionaria um pipeline inteiro para
/// rotear uma rota. Justificativa completa no PLAN secao 2.2.
///
/// Nao ha codigo de autenticacao: o JWT authorizer do API Gateway rejeita antes
/// de invocar esta funcao. Pela RN8 nao existe verificacao de role, grupo ou
/// claim — qualquer conta da organizacao ve o painel. E decisao de negocio
/// registrada, nao omissao.
///
/// Nenhum header de CORS e emitido aqui: o CORS esta configurado no API Gateway,
/// restrito a origem do Amplify. O prototipo enviava
/// "Access-Control-Allow-Origin: *" e conflitava com essa configuracao.
/// </summary>
public class Function
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    private readonly AniversariantesService _service;

    public Function()
        : this(new AniversariantesService(new AniversarianteRepository(new SagConnection())))
    {
    }

    public Function(AniversariantesService service) => _service = service;

    public async Task<APIGatewayHttpApiV2ProxyResponse> FunctionHandler(
        APIGatewayHttpApiV2ProxyRequest request, ILambdaContext context)
    {
        if (!string.Equals(request.RawPath, "/aniversariantes", StringComparison.Ordinal))
            return Erro(404, "Rota nao encontrada.");

        try
        {
            var painel = await _service.ObterDoDiaAsync(DateTimeOffset.UtcNow);

            // Dia sem aniversariante devolve 200 com lista vazia (C8). Nao e 204
            // nem 404: acontece em ~41% dos dias, e o caso mais comum.
            return Ok(painel);
        }
        catch (Microsoft.Data.SqlClient.SqlException e)
        {
            // Detalhe apenas no CloudWatch. A resposta nunca carrega connection
            // string, nome de servidor ou nome de objeto do legado.
            context.Logger.LogError($"Falha de banco ao consultar aniversariantes: {e}");
            return Erro(503, "Servico temporariamente indisponivel.");
        }
        catch (Exception e)
        {
            context.Logger.LogError($"Falha inesperada ao consultar aniversariantes: {e}");
            return Erro(500, "Ocorreu um erro interno.");
        }
    }

    private static APIGatewayHttpApiV2ProxyResponse Ok(PainelDto painel) =>
        new()
        {
            StatusCode = 200,
            Headers = new Dictionary<string, string>
            {
                ["Content-Type"] = "application/json; charset=utf-8",
                ["Cache-Control"] = "no-store",
            },
            Body = JsonSerializer.Serialize(painel, Json),
        };

    private static APIGatewayHttpApiV2ProxyResponse Erro(int status, string mensagem) =>
        new()
        {
            StatusCode = status,
            Headers = new Dictionary<string, string>
            {
                ["Content-Type"] = "application/json; charset=utf-8",
            },
            Body = JsonSerializer.Serialize(new { mensagem }, Json),
        };
}
