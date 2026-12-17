namespace AgendaApi.Aniversariantes;

/// <summary>
/// Uma linha por PESSOA — a query agrega cargos e lojas com STRING_AGG, entao
/// nao ha produto cartesiano para desfazer aqui.
/// </summary>
public sealed class AniversarianteRow
{
    /// <summary>
    /// Vem da query com CAST para NVARCHAR — mesmo padrao do CasaWork, que
    /// trata COD_USUARIO como string para nao depender do tipo no legado.
    /// </summary>
    public string CodUsuario { get; init; } = string.Empty;

    public string Nome { get; init; } = string.Empty;

    /// <summary>Cargos ja concatenados com " | " (C4).</summary>
    public string? Cargos { get; init; }

    /// <summary>Lojas ja concatenadas com " | " (C3).</summary>
    public string? Lojas { get; init; }

    // RN5 — os tres telefones chegam crus. A precedencia e a classificacao
    // acontecem no service, que precisa poder cair para o proximo quando um
    // deles nao normaliza.
    public string? DddCelular { get; init; }
    public string? Celular { get; init; }
    public string? DddComercial { get; init; }
    public string? Comercial { get; init; }
    public string? DddResidencial { get; init; }
    public string? Residencial { get; init; }
}

/// <summary>
/// RN1 — lista fechada de cargos de pessoa de loja.
///
/// RN2 proibe selecionar por hierarquia: a hierarquia 51 contem, junto aos
/// cargos reais, listas de mala direta que nao sao cargos (527 Responsaveis CS,
/// 694 Responsavel pelo Casa Premium, 706 Pesquisa de Qualidade, 707 Banco de
/// Oportunidades, 828, 834, 841, 889). A selecao e sempre por esta lista.
///
/// Medido em 11/12/2026: os 8 codigos estao ativos (St_Classificacao_N2 = 1),
/// todos na hierarquia 51. Nao ha cargo extinto na lista.
///
/// O nome exibido no card vem de BNP_CLASSIFICACOES_NIVEL2.Desc_Classificacao_N2,
/// para o painel nao divergir do cadastro. Os nomes abaixo sao referencia de
/// leitura do codigo.
/// </summary>
public static class Cargos
{
    public static readonly int[] Codigos =
    [
        448, // Gerente (Loja)
        449, // Responsavel pelo Marketing (Loja)
        450, // Titular (Loja)
        451, // Responsavel (Loja)
        472, // Titular (Restaurante)
        473, // Gerente (Restaurante)
        474, // Responsavel pelo Marketing (Restaurante)
        475, // Responsavel (Restaurante)
    ];
}
