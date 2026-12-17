using System.Text.RegularExpressions;

namespace AgendaApi.Aniversariantes;

public sealed partial class AniversariantesService(IAniversarianteRepository repositorio)
{
    public async Task<PainelDto> ObterDoDiaAsync(DateTimeOffset agora, CancellationToken ct = default)
    {
        var hoje = DataReferencia.Hoje(agora);
        var rows = await repositorio.BuscarDoDiaAsync(hoje, DataReferencia.ParesAniversario(hoje), ct);

        // Ordenacao alfabetica ja vem do SQL; reordenar aqui garante o
        // criterio de cultura pt-BR para acentos.
        var pessoas = rows
            .Select(Montar)
            .OrderBy(p => p.Nome, StringComparer.CurrentCulture)
            .ToList();

        return new PainelDto(hoje.ToString("yyyy-MM-dd"), pessoas);
    }

    private static PessoaDeLojaDto Montar(AniversarianteRow row) =>
        new(
            Nome: Limpar(row.Nome) ?? string.Empty,
            Cargos: Limpar(row.Cargos),
            Lojas: Limpar(row.Lojas),
            Telefone: EscolherTelefone(row));

    /// <summary>
    /// RN5 — precedencia celular (1), comercial (2), residencial (3).
    ///
    /// A queda para o proximo so acontece quando o anterior NAO normaliza: um
    /// slot preenchido com lixo nao deve esconder um numero bom no slot
    /// seguinte. Por isso os tres vem crus do banco, em vez de um TOP 1 no SQL.
    ///
    /// C7 — sem nenhum telefone, devolve null e o card omite a area de contato.
    /// </summary>
    private static TelefoneDto? EscolherTelefone(AniversarianteRow row) =>
        TelefoneNormalizer.Normalizar(row.DddCelular, row.Celular)
        ?? TelefoneNormalizer.Normalizar(row.DddComercial, row.Comercial)
        ?? TelefoneNormalizer.Normalizar(row.DddResidencial, row.Residencial);

    /// <summary>
    /// Normaliza espacos vindos do cadastro legado. O cargo 475 esta gravado
    /// como "Responsavel  (Restaurante)", com espaco duplo, e o HTML colapsaria
    /// na renderizacao mas o valor seguiria errado na API.
    /// </summary>
    private static string? Limpar(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : EspacosRepetidos().Replace(valor, " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex EspacosRepetidos();
}
