namespace AgendaApi.Aniversariantes;

public sealed class AniversariantesService(IAniversarianteRepository repositorio)
{
    public async Task<PainelDto> ObterDoDiaAsync(DateTimeOffset agora, CancellationToken ct = default)
    {
        var hoje = DataReferencia.Hoje(agora);
        var rows = await repositorio.BuscarDoDiaAsync(hoje, DataReferencia.ParesAniversario(hoje), ct);

        // Ordenacao alfabetica ja vem do SQL; reordenar aqui garante o
        // criterio de cultura pt-BR para acentos.
        var pessoas = rows
            .Select(r => new PessoaDeLojaDto(r.Nome.Trim()))
            .OrderBy(p => p.Nome, StringComparer.CurrentCulture)
            .ToList();

        return new PainelDto(hoje.ToString("yyyy-MM-dd"), pessoas);
    }
}
