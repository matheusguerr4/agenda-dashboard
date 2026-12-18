namespace AgendaApi.Aniversariantes;

/// <summary>
/// Uma linha por TELEFONE da pessoa. Quem tem tres telefones vem em tres
/// linhas, com Nome, Cargos e Lojas repetidos — o service reagrupa por
/// <see cref="CodUsuario"/>.
///
/// Quem nao tem telefone vem em uma linha com os campos de telefone nulos
/// (LEFT JOIN).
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

    /// <summary>
    /// Tipo do telefone no cadastro. Ver <see cref="TiposTelefone"/>.
    /// Nulo quando a pessoa nao tem telefone cadastrado.
    /// </summary>
    public int? CodTipoTelefone { get; init; }

    public string? Ddd { get; init; }

    public string? Telefone { get; init; }
}

/// <summary>
/// Tipos de telefone do cadastro SAG.
///
/// A tela de cadastro oferece 11 opcoes: Celular, Comercial, Residencial, Fax,
/// Recado, Internacional, Portal, Escritorio, Matriz, Fabrica e Outros.
/// Nenhuma tabela de dominio foi encontrada no banco, e todo o ecossistema
/// (CasaWork, IntegracaoCRM, IntegracaoContatos) fixa 1/2/3 no codigo sem
/// documentar o resto.
///
/// Medido na populacao do painel em 18/12/2026, os codigos em uso sao:
///   1  = 366 telefones / 337 pessoas   (Celular — confirmado pelos dados)
///   2  = 217 telefones / 161 pessoas   (Comercial — confirmado)
///   3  =  26 telefones /  24 pessoas   (Residencial — confirmado)
///   8  =  11 telefones /  11 pessoas   (nao confirmado)
///   9  =   1 telefone  /   1 pessoa    (nao confirmado)
///   99 =   3 telefones /   2 pessoas   (nao confirmado)
///
/// Por isso so rotulamos 1, 2 e 3. Os demais aparecem sem rotulo, com o numero
/// e a acao de ligar — melhor que inventar um nome errado ou esconder o
/// telefone de alguem.
/// </summary>
public static class TiposTelefone
{
    public const int Celular = 1;
    public const int Comercial = 2;
    public const int Residencial = 3;

    public static string? Rotulo(int? cod) => cod switch
    {
        Celular => "Celular",
        Comercial => "Comercial",
        Residencial => "Residencial",
        _ => null,
    };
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
