namespace AgendaApi.Aniversariantes;

/// <summary>Contrato de resposta de GET /aniversariantes.</summary>
/// <remarks>
/// RN6: e-mail nao e exibido e, por decisao de projeto, tambem nao e
/// trafegado. Nao existe campo de e-mail aqui nem na query.
/// </remarks>
public sealed record PainelDto(
    string Data,
    IReadOnlyList<PessoaDeLojaDto> PessoasDeLoja);

/// <summary>
/// Cargos e Lojas chegam ja concatenados com " | ", como a SPEC mostra no
/// mockup do card. A juncao e feita no SQL para nao haver duas regras de
/// formatacao em lugares diferentes.
///
/// Telefones vem como LISTA: a pessoa pode ter varios, inclusive varios do
/// mesmo tipo. Lista vazia quando nao ha nenhum — o card omite a area de
/// contato (C7).
/// </summary>
public sealed record PessoaDeLojaDto(
    string Nome,
    string? Cargos,
    string? Lojas,
    IReadOnlyList<TelefoneDto> Telefones);

/// <summary>
/// Telefone normalizado pela RN5.
///
/// Rotulo e o tipo do cadastro ("Celular", "Comercial", "Residencial") ou null
/// para os tipos cujo significado nao esta confirmado — ver
/// <see cref="TiposTelefone"/>.
///
/// E164 so vem preenchido quando Whatsapp e true.
/// </summary>
public sealed record TelefoneDto(
    string Exibicao,
    string? E164,
    string Tipo,
    bool Whatsapp,
    string? Rotulo = null);
