using Microsoft.Data.SqlClient;

namespace AgendaApi.Aniversariantes;

/// <summary>
/// Conexao com o SAG legado, no padrao do sso-service.
///
/// A connection string vem de variavel de ambiente, nao do Secrets Manager:
/// a Lambda roda em subnet privada sem NAT e sem VPC endpoint, portanto nao
/// alcanca a API do Secrets Manager. Decisao registrada no PLAN secao 4.1.
/// </summary>
public sealed class SagConnection
{
    private readonly string _connectionString;

    public SagConnection()
    {
        _connectionString = Environment.GetEnvironmentVariable("SAG_CONNECTION")
            ?? throw new InvalidOperationException(
                "Variavel de ambiente SAG_CONNECTION nao configurada.");
    }

    public SqlConnection Create() => new(_connectionString);
}
