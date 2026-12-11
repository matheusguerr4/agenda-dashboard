using AgendaApi.Aniversariantes;
using Xunit;

namespace AgendaApi.Tests;

/// <summary>
/// RN5. E o ponto onde um erro manda mensagem de WhatsApp para o numero errado
/// de um titular de dados — por isso tem teste proprio.
/// </summary>
public class TelefoneNormalizerTests
{
    [Theory]
    // DDD + 9 digitos, assinante iniciando 6-9 → celular, 55 + numero
    [InlineData("21", "991220427", "5521991220427", "CELULAR", true)]
    [InlineData("21", "961234567", "5521961234567", "CELULAR", true)]
    // DDD de fora do Rio: nenhuma inferencia, o DDD vem como esta na base
    [InlineData("11", "987654321", "5511987654321", "CELULAR", true)]
    [InlineData("33", "988887777", "5533988887777", "CELULAR", true)]
    [InlineData("37", "999998888", "5537999998888", "CELULAR", true)]
    // DDD + 8 digitos iniciando 6-9 → celular antigo, insere o nono digito
    [InlineData("21", "91220427", "5521991220427", "CELULAR", true)]
    [InlineData("21", "87654321", "5521987654321", "CELULAR", true)]
    // DDD + 8 digitos iniciando 2-5 → fixo, sem link
    [InlineData("21", "24312345", null, "FIXO", false)]
    [InlineData("21", "35551234", null, "FIXO", false)]
    public void Classifica_por_contagem_de_digitos_e_primeiro_digito_do_assinante(
        string ddd, string numero, string? e164Esperado, string tipoEsperado, bool whatsappEsperado)
    {
        var resultado = TelefoneNormalizer.Normalizar(ddd, numero);

        Assert.NotNull(resultado);
        Assert.Equal(tipoEsperado, resultado!.Tipo);
        Assert.Equal(whatsappEsperado, resultado.Whatsapp);
        Assert.Equal(e164Esperado, resultado.E164);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("   ", null)]
    public void Sem_telefone_devolve_null(string? ddd, string? numero) =>
        Assert.Null(TelefoneNormalizer.Normalizar(ddd, numero));

    [Fact]
    public void Numero_gravado_com_55_nao_duplica_o_codigo_de_pais()
    {
        var resultado = TelefoneNormalizer.Normalizar(null, "5521991220427");

        Assert.Equal("5521991220427", resultado!.E164);
        Assert.Equal("CELULAR", resultado.Tipo);
    }

    [Fact]
    public void Ddd_55_nao_e_confundido_com_codigo_de_pais()
    {
        // 55 tambem e DDD valido (Santa Maria/RS). Um corte por prefixo
        // transformaria este celular legitimo em numero de 9 digitos.
        var resultado = TelefoneNormalizer.Normalizar("55", "991220427");

        Assert.Equal("5555991220427", resultado!.E164);
        Assert.Equal("CELULAR", resultado.Tipo);
    }

    [Fact]
    public void Formato_fora_do_previsto_exibe_cru_sem_link()
    {
        var resultado = TelefoneNormalizer.Normalizar(null, "1234");

        Assert.Equal("DESCONHECIDO", resultado!.Tipo);
        Assert.False(resultado.Whatsapp);
        Assert.Null(resultado.E164);
        Assert.Equal("1234", resultado.Exibicao);
    }

    [Fact]
    public void Mascara_de_exibicao_ignora_pontuacao_da_base()
    {
        var resultado = TelefoneNormalizer.Normalizar("(21)", "99122-0427");

        Assert.Equal("(21) 99122-0427", resultado!.Exibicao);
    }
}
