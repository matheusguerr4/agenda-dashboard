namespace AgendaApi.Aniversariantes;

/// <summary>Contrato de resposta de GET /aniversariantes.</summary>
/// <remarks>
/// RN6: e-mail nao e exibido e, por decisao de projeto, tambem nao e
/// trafegado. Nao existe campo de e-mail aqui nem na query.
///
/// Fase 2 acrescenta Cargos, Lojas e Telefone a PessoaDeLojaDto — adicao de
/// campos, sem quebrar o contrato da fase 1.
/// </remarks>
public sealed record PainelDto(
    string Data,
    IReadOnlyList<PessoaDeLojaDto> PessoasDeLoja);

public sealed record PessoaDeLojaDto(string Nome);

/// <summary>
/// Telefone normalizado pela RN5. Ainda nao usado pelo endpoint: entra na
/// fase 2, junto de cargo e loja. O <see cref="TelefoneNormalizer"/> que o
/// produz ja esta implementado e coberto por testes.
///
/// E164 so vem preenchido quando Whatsapp e true.
/// </summary>
public sealed record TelefoneDto(
    string Exibicao,
    string? E164,
    string Tipo,
    bool Whatsapp);
