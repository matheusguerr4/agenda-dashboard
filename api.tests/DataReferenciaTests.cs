using AgendaApi.Aniversariantes;
using Xunit;

namespace AgendaApi.Tests;

/// <summary>
/// Fuso + RN4. O prototipo usava DateTime.UtcNow, o que fazia o painel mostrar
/// os aniversariantes de amanha entre 21h e meia-noite de Brasilia.
/// </summary>
public class DataReferenciaTests
{
    [Fact]
    public void Antes_das_21h_de_Brasilia_a_data_e_o_dia_corrente()
    {
        // 10/12/2026 20:59 BRT = 10/12/2026 23:59 UTC
        var agora = new DateTimeOffset(2026, 12, 10, 23, 59, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 12, 10), DataReferencia.Hoje(agora));
    }

    [Fact]
    public void Depois_das_21h_de_Brasilia_a_data_UTC_ja_virou_mas_a_de_Brasilia_nao()
    {
        // 10/12/2026 21:01 BRT = 11/12/2026 00:01 UTC
        var agora = new DateTimeOffset(2026, 12, 11, 0, 1, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 12, 10), DataReferencia.Hoje(agora));
    }

    [Fact]
    public void Em_28_02_de_ano_nao_bissexto_inclui_os_nascidos_em_29_02()
    {
        var pares = DataReferencia.ParesAniversario(new DateOnly(2027, 2, 28));

        Assert.Equal(2, pares.Count);
        Assert.Contains(new ParMesDia(2, 28), pares);
        Assert.Contains(new ParMesDia(2, 29), pares);
    }

    [Fact]
    public void Em_28_02_de_ano_bissexto_nao_antecipa_o_29()
    {
        var pares = DataReferencia.ParesAniversario(new DateOnly(2028, 2, 28));

        Assert.Single(pares);
        Assert.Equal(new ParMesDia(2, 28), pares[0]);
    }

    [Fact]
    public void Em_29_02_de_ano_bissexto_usa_a_propria_data()
    {
        var pares = DataReferencia.ParesAniversario(new DateOnly(2028, 2, 29));

        Assert.Single(pares);
        Assert.Equal(new ParMesDia(2, 29), pares[0]);
    }

    [Fact]
    public void Dia_comum_devolve_um_unico_par()
    {
        var pares = DataReferencia.ParesAniversario(new DateOnly(2026, 12, 10));

        Assert.Single(pares);
        Assert.Equal(new ParMesDia(12, 10), pares[0]);
    }
}
