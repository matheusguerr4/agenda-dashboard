namespace AgendaApi.Aniversariantes;

/// <summary>
/// Linha da query da fase 1: uma por pessoa (o DISTINCT da query ja colapsa as
/// combinacoes de cargo e loja).
///
/// Na fase 2 o grao volta a ser pessoa x cargo x loja e esta classe recebe
/// Cargo, Loja, Ddd, Telefone e TipoTelefoneSag — ver
/// sql/05-fase2-enriquecimento.sql.
/// </summary>
public sealed class AniversarianteRow
{
    /// <summary>
    /// Vem da query com CAST para NVARCHAR — mesmo padrao do CasaWork, que
    /// trata COD_USUARIO como string para nao depender do tipo no legado.
    /// </summary>
    public string CodUsuario { get; init; } = string.Empty;

    public string Nome { get; init; } = string.Empty;
}

/// <summary>
/// RN1 — lista fechada de cargos de pessoa de loja.
///
/// RN2 proibe selecionar por hierarquia: a hierarquia 51 contem, junto aos
/// cargos reais, listas de mala direta que nao sao cargos (527 Responsaveis CS,
/// 694 Responsavel pelo Casa Premium, 706 Pesquisa de Qualidade, 707 Banco de
/// Oportunidades, 828, 834, 841, 889). A selecao e sempre por esta lista.
///
/// Na fase 2 o nome exibido no card vem de
/// BNP_CLASSIFICACOES_NIVEL2.Desc_Classificacao_N2, para o painel nao divergir
/// do cadastro. Os nomes abaixo sao referencia de leitura do codigo.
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
