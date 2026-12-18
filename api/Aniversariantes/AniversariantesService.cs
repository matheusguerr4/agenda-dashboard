using System.Text.RegularExpressions;

namespace AgendaApi.Aniversariantes;

public sealed partial class AniversariantesService(IAniversarianteRepository repositorio)
{
    public async Task<PainelDto> ObterDoDiaAsync(DateTimeOffset agora, CancellationToken ct = default)
    {
        var hoje = DataReferencia.Hoje(agora);
        var rows = await repositorio.BuscarDoDiaAsync(hoje, DataReferencia.ParesAniversario(hoje), ct);

        // A query devolve uma linha por telefone; aqui volta a ser uma por pessoa.
        var pessoas = rows
            .GroupBy(r => r.CodUsuario, StringComparer.Ordinal)
            .Select(Montar)
            .OrderBy(p => p.Nome, StringComparer.CurrentCulture)
            .ToList();

        return new PainelDto(hoje.ToString("yyyy-MM-dd"), pessoas);
    }

    private static PessoaDeLojaDto Montar(IGrouping<string, AniversarianteRow> grupo)
    {
        var primeira = grupo.First();

        return new PessoaDeLojaDto(
            Nome: Limpar(primeira.Nome) ?? string.Empty,
            Cargos: Limpar(primeira.Cargos),
            Lojas: Limpar(primeira.Lojas),
            Telefones: Telefones(grupo));
    }

    /// <summary>
    /// Todos os telefones da pessoa, nao apenas um.
    ///
    /// A RN5 original elegia um unico numero por precedencia (celular, depois
    /// comercial, depois residencial). Na pratica isso escondia contato: 35
    /// pessoas da populacao tem mais de um celular e 81 tem mais de um
    /// comercial. Agora a precedencia define apenas a ORDEM de exibicao.
    ///
    /// A ordem vem do SQL (Cod_Tipo_Telefone, Cod_Telefone); aqui so
    /// normalizamos e removemos repetidos.
    ///
    /// C7 — sem nenhum telefone, a lista fica vazia e o card omite a area de
    /// contato.
    /// </summary>
    private static IReadOnlyList<TelefoneDto> Telefones(IEnumerable<AniversarianteRow> rows)
    {
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        var telefones = new List<TelefoneDto>();

        foreach (var row in rows)
        {
            var telefone = TelefoneNormalizer.Normalizar(row.Ddd, row.Telefone);
            if (telefone is null) continue;

            // O mesmo numero costuma estar cadastrado em mais de um tipo — a
            // base tem casos de celular e comercial identicos. Exibir duas
            // vezes e so ruido.
            var chave = telefone.E164 ?? telefone.Exibicao;
            if (!vistos.Add(chave)) continue;

            telefones.Add(telefone with { Rotulo = TiposTelefone.Rotulo(row.CodTipoTelefone) });
        }

        return telefones;
    }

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
