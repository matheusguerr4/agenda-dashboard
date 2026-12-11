namespace AgendaApi.Aniversariantes;

/// <summary>
/// RN5 — normalizacao de telefone.
///
/// Funcao pura: a classificacao da linha sai da contagem de digitos e do
/// primeiro digito do assinante, nunca do Cod_Tipo_Telefone do SAG (esse
/// serve apenas para desempatar qual telefone usar — ver AniversariantesService).
///
/// Nenhuma inferencia de DDD e permitida: a base tem DDDs de fora do Rio
/// (11, 33 e 37 observados).
/// </summary>
public static class TelefoneNormalizer
{
    public static TelefoneDto? Normalizar(string? ddd, string? numero)
    {
        var digitos = SoDigitos(ddd) + SoDigitos(numero);
        if (digitos.Length == 0) return null;

        digitos = RemoverCodigoPais(digitos);

        return digitos.Length switch
        {
            // DDD + 9 digitos — celular atual
            11 when EhAssinanteCelular(digitos[2]) =>
                new TelefoneDto(
                    Exibicao: $"({digitos[..2]}) {digitos[2..7]}-{digitos[7..]}",
                    E164: $"55{digitos}",
                    Tipo: nameof(TipoTelefone.CELULAR),
                    Whatsapp: true),

            // DDD + 8 digitos iniciando 6-9 — celular antigo, falta o nono digito
            10 when EhAssinanteCelular(digitos[2]) =>
                new TelefoneDto(
                    Exibicao: $"({digitos[..2]}) {digitos[2..6]}-{digitos[6..]}",
                    E164: $"55{digitos[..2]}9{digitos[2..]}",
                    Tipo: nameof(TipoTelefone.CELULAR),
                    Whatsapp: true),

            // DDD + 8 digitos iniciando 2-5 — linha fixa, sem WhatsApp
            10 when digitos[2] is >= '2' and <= '5' =>
                new TelefoneDto(
                    Exibicao: $"({digitos[..2]}) {digitos[2..6]}-{digitos[6..]}",
                    E164: null,
                    Tipo: nameof(TipoTelefone.FIXO),
                    Whatsapp: false),

            // Qualquer outro formato: exibe cru, sem link
            _ => new TelefoneDto(
                    Exibicao: digitos,
                    E164: null,
                    Tipo: nameof(TipoTelefone.DESCONHECIDO),
                    Whatsapp: false),
        };
    }

    private static bool EhAssinanteCelular(char primeiroDigitoDoAssinante) =>
        primeiroDigitoDoAssinante is >= '6' and <= '9';

    /// <summary>
    /// Remove o 55 de pais apenas quando o comprimento confirma que ele e
    /// codigo de pais (12 ou 13 digitos).
    ///
    /// O corte nao pode ser feito so pelo prefixo: 55 tambem e DDD valido
    /// (Santa Maria/RS), e um numero legitimo "55 9xxxx-xxxx" tem 11 digitos.
    /// Cortar por prefixo corromperia esses numeros.
    /// </summary>
    private static string RemoverCodigoPais(string digitos) =>
        digitos.Length is 12 or 13 && digitos.StartsWith("55", StringComparison.Ordinal)
            ? digitos[2..]
            : digitos;

    private static string SoDigitos(string? valor) =>
        string.IsNullOrWhiteSpace(valor)
            ? string.Empty
            : string.Concat(valor.Where(char.IsDigit));
}

public enum TipoTelefone
{
    CELULAR,
    FIXO,
    DESCONHECIDO,
}
