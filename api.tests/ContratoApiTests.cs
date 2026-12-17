using System.Text.Json;
using System.Text.Json.Serialization;
using AgendaApi.Aniversariantes;
using Xunit;

namespace AgendaApi.Tests;

/// <summary>
/// O frontend le painel.data, painel.pessoasDeLoja e pessoa.nome. Se a politica
/// de nomes do JSON mudar, a tela quebra silenciosamente — renderiza "undefined"
/// sem erro no console. Estes testes travam o contrato.
/// </summary>
public class ContratoApiTests
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    [Fact]
    public void Payload_usa_camelCase_nas_chaves_que_o_frontend_le()
    {
        var painel = new PainelDto("2026-12-10", [
            new PessoaDeLojaDto(
                "Alexandre Pazzini",
                "Titular (Loja)",
                "Way Design | Way Design Garden | Way Design Outlet",
                new TelefoneDto("(21) 99122-0427", "5521991220427", "CELULAR", true)),
        ]);

        var json = JsonSerializer.Serialize(painel, Json);

        Assert.Contains("\"data\":\"2026-12-10\"", json);
        Assert.Contains("\"pessoasDeLoja\":", json);
        Assert.Contains("\"nome\":\"Alexandre Pazzini\"", json);
        Assert.Contains("\"cargos\":", json);
        Assert.Contains("\"lojas\":", json);
        Assert.Contains("\"telefone\":", json);
        Assert.Contains("\"whatsapp\":true", json);
        Assert.Contains("\"e164\":\"5521991220427\"", json);
    }

    [Fact]
    public void Dia_sem_aniversariante_serializa_lista_vazia_e_nao_null()
    {
        // C8 — o card agregador permanece e exibe a mensagem de vazio. Um null
        // aqui quebraria o .map() do frontend.
        var json = JsonSerializer.Serialize(new PainelDto("2026-12-10", []), Json);

        Assert.Contains("\"pessoasDeLoja\":[]", json);
    }
}

/// <summary>
/// RN5 aplicada sobre a linha completa: qual dos tres telefones o card usa.
/// </summary>
public class PrecedenciaTelefoneTests
{
    private static AgendaApi.Aniversariantes.PainelDto Montar(AgendaApi.Aniversariantes.AniversarianteRow row)
    {
        var svc = new AgendaApi.Aniversariantes.AniversariantesService(new RepoFake(row));
        return svc.ObterDoDiaAsync(DateTimeOffset.UtcNow).GetAwaiter().GetResult();
    }

    private sealed class RepoFake(AgendaApi.Aniversariantes.AniversarianteRow row)
        : AgendaApi.Aniversariantes.IAniversarianteRepository
    {
        public Task<IReadOnlyList<AgendaApi.Aniversariantes.AniversarianteRow>> BuscarDoDiaAsync(
            DateOnly hoje,
            IReadOnlyList<AgendaApi.Aniversariantes.ParMesDia> pares,
            CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<AgendaApi.Aniversariantes.AniversarianteRow>>([row]);
    }

    [Fact]
    public void Celular_tem_precedencia_sobre_comercial_e_residencial()
    {
        var p = Montar(new AgendaApi.Aniversariantes.AniversarianteRow
        {
            Nome = "Teste",
            DddCelular = "21", Celular = "991220427",
            DddComercial = "21", Comercial = "24312345",
            DddResidencial = "21", Residencial = "35551234",
        }).PessoasDeLoja[0];

        Assert.Equal("5521991220427", p.Telefone!.E164);
        Assert.True(p.Telefone.Whatsapp);
    }

    [Fact]
    public void Slot_de_celular_invalido_cai_para_o_comercial()
    {
        // O motivo de os tres virem crus do banco em vez de um TOP 1 no SQL:
        // lixo no slot de maior precedencia nao pode esconder um numero bom.
        var p = Montar(new AgendaApi.Aniversariantes.AniversarianteRow
        {
            Nome = "Teste",
            DddCelular = "", Celular = "   ",
            DddComercial = "21", Comercial = "24312345",
        }).PessoasDeLoja[0];

        Assert.Equal("FIXO", p.Telefone!.Tipo);
        Assert.False(p.Telefone.Whatsapp);
    }

    [Fact]
    public void Sem_nenhum_telefone_o_card_omite_a_area_de_contato()
    {
        var p = Montar(new AgendaApi.Aniversariantes.AniversarianteRow { Nome = "Teste" }).PessoasDeLoja[0];

        Assert.Null(p.Telefone);
    }

    [Fact]
    public void Espaco_duplo_do_cadastro_e_normalizado()
    {
        // O cargo 475 esta gravado como "Responsável  (Restaurante)".
        var p = Montar(new AgendaApi.Aniversariantes.AniversarianteRow
        {
            Nome = "Teste",
            Cargos = "Responsável  (Restaurante)",
        }).PessoasDeLoja[0];

        Assert.Equal("Responsável (Restaurante)", p.Cargos);
    }
}
