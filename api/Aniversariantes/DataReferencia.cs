namespace AgendaApi.Aniversariantes;

/// <summary>
/// Resolve "hoje" e os pares mes/dia que devem ser considerados aniversario.
///
/// O prototipo usava DateTime.UtcNow: entre 21h e meia-noite de Brasilia a data
/// UTC ja virou, e o painel mostraria os aniversariantes de amanha. Toda data
/// aqui e resolvida em America/Sao_Paulo.
/// </summary>
public static class DataReferencia
{
    /// <summary>
    /// O Brasil nao tem mais horario de verao desde 2019, portanto o offset fixo
    /// e um fallback seguro quando a tzdata nao esta disponivel no runtime.
    /// </summary>
    private static readonly TimeSpan OffsetBrasilia = TimeSpan.FromHours(-3);

    private static readonly TimeZoneInfo? FusoSaoPaulo = ResolverFuso();

    public static DateOnly Hoje(DateTimeOffset agora) =>
        FusoSaoPaulo is null
            ? DateOnly.FromDateTime(agora.ToOffset(OffsetBrasilia).DateTime)
            : DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(agora, FusoSaoPaulo).DateTime);

    /// <summary>
    /// RN4 — nascidos em 29/02 aparecem em 28/02 nos anos nao bissextos.
    /// Devolve 1 par normalmente, 2 pares em 28/02 de ano nao bissexto.
    /// </summary>
    public static IReadOnlyList<ParMesDia> ParesAniversario(DateOnly hoje)
    {
        var pares = new List<ParMesDia> { new(hoje.Month, hoje.Day) };

        if (hoje is { Month: 2, Day: 28 } && !DateTime.IsLeapYear(hoje.Year))
            pares.Add(new ParMesDia(2, 29));

        return pares;
    }

    private static TimeZoneInfo? ResolverFuso()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return null;
        }
    }
}

public readonly record struct ParMesDia(int Mes, int Dia);
