using System.Text.Json;
using System.Text.Json.Serialization;
using AgendaApi.Aniversariantes;
using Xunit;

namespace AgendaApi.Tests;

/// <summary>
/// O frontend le painel.data, painel.pessoasDeLoja e pessoa.nome. Se a politica
/// de nomes do JSON mudar, a tela quebra silenciosamente — renderiza "undefined"
/// sem erro no console. Estes testes travam o contrato.
/// </summary>
public class ContratoApiTests
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    [Fact]
    public void Payload_usa_camelCase_nas_chaves_que_o_frontend_le()
    {
        var painel = new PainelDto("2026-12-10", [new PessoaDeLojaDto("Alexandre Pazzini")]);

        var json = JsonSerializer.Serialize(painel, Json);

        Assert.Contains("\"data\":\"2026-12-10\"", json);
        Assert.Contains("\"pessoasDeLoja\":", json);
        Assert.Contains("\"nome\":\"Alexandre Pazzini\"", json);
    }

    [Fact]
    public void Dia_sem_aniversariante_serializa_lista_vazia_e_nao_null()
    {
        // C8 — o card agregador permanece e exibe a mensagem de vazio. Um null
        // aqui quebraria o .map() do frontend.
        var json = JsonSerializer.Serialize(new PainelDto("2026-12-10", []), Json);

        Assert.Contains("\"pessoasDeLoja\":[]", json);
    }
}
