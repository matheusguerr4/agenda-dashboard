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
                [new TelefoneDto("(21) 99122-0427", "5521991220427", "CELULAR", true, "Celular")]),
        ]);

        var json = JsonSerializer.Serialize(painel, Json);

        Assert.Contains("\"data\":\"2026-12-10\"", json);
        Assert.Contains("\"pessoasDeLoja\":", json);
        Assert.Contains("\"nome\":\"Alexandre Pazzini\"", json);
        Assert.Contains("\"cargos\":", json);
        Assert.Contains("\"lojas\":", json);
        Assert.Contains("\"telefones\":[", json);
        Assert.Contains("\"rotulo\":\"Celular\"", json);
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
/// RN5 revista: o card exibe TODOS os telefones, nao apenas um.
/// </summary>
public class TelefonesDoCardTests
{
    private static AgendaApi.Aniversariantes.PessoaDeLojaDto MontarVarios(
        params AgendaApi.Aniversariantes.AniversarianteRow[] rows)
    {
        var svc = new AgendaApi.Aniversariantes.AniversariantesService(new RepoMulti(rows));
        return svc.ObterDoDiaAsync(DateTimeOffset.UtcNow).GetAwaiter().GetResult().PessoasDeLoja[0];
    }

    private sealed class RepoMulti(AgendaApi.Aniversariantes.AniversarianteRow[] rows)
        : AgendaApi.Aniversariantes.IAniversarianteRepository
    {
        public Task<IReadOnlyList<AgendaApi.Aniversariantes.AniversarianteRow>> BuscarDoDiaAsync(
            DateOnly hoje,
            IReadOnlyList<AgendaApi.Aniversariantes.ParMesDia> pares,
            CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<AgendaApi.Aniversariantes.AniversarianteRow>>(rows);
    }

    [Fact]
    public void Dois_celulares_aparecem_os_dois()
    {
        // O defeito que motivou a mudanca: MAX(CASE WHEN tipo = 1 ...) devolvia
        // um unico celular. 35 pessoas da populacao tem mais de um.
        var p = MontarVarios(
            new AniversarianteRow { CodUsuario = "1", Nome = "Teste", CodTipoTelefone = 1, Ddd = "21", Telefone = "991220427" },
            new AniversarianteRow { CodUsuario = "1", Nome = "Teste", CodTipoTelefone = 1, Ddd = "21", Telefone = "974566361" });

        Assert.Equal(2, p.Telefones.Count);
        Assert.All(p.Telefones, t => Assert.True(t.Whatsapp));
        Assert.All(p.Telefones, t => Assert.Equal("Celular", t.Rotulo));
    }

    [Fact]
    public void Tipos_diferentes_aparecem_com_seus_rotulos()
    {
        var p = MontarVarios(
            new AniversarianteRow { CodUsuario = "1", Nome = "Teste", CodTipoTelefone = 1, Ddd = "21", Telefone = "991220427" },
            new AniversarianteRow { CodUsuario = "1", Nome = "Teste", CodTipoTelefone = 2, Ddd = "21", Telefone = "24312345" },
            new AniversarianteRow { CodUsuario = "1", Nome = "Teste", CodTipoTelefone = 3, Ddd = "21", Telefone = "35551234" });

        Assert.Equal(["Celular", "Comercial", "Residencial"], p.Telefones.Select(t => t.Rotulo));
        Assert.True(p.Telefones[0].Whatsapp);
        Assert.False(p.Telefones[1].Whatsapp);   // fixo, mesmo sob rotulo Comercial
        Assert.False(p.Telefones[2].Whatsapp);
    }

    [Fact]
    public void Mesmo_numero_em_dois_tipos_aparece_uma_vez_so()
    {
        // Caso real na base: o mesmo numero cadastrado como celular e comercial.
        var p = MontarVarios(
            new AniversarianteRow { CodUsuario = "1", Nome = "Teste", CodTipoTelefone = 1, Ddd = "21", Telefone = "999025907" },
            new AniversarianteRow { CodUsuario = "1", Nome = "Teste", CodTipoTelefone = 2, Ddd = "21", Telefone = "999025907" });

        Assert.Single(p.Telefones);
        Assert.Equal("Celular", p.Telefones[0].Rotulo);
    }

    [Fact]
    public void Tipo_sem_significado_confirmado_fica_sem_rotulo()
    {
        // Os tipos 8, 9 e 99 existem na base e ninguem documentou o que sao.
        // Melhor exibir o numero sem rotulo do que inventar um nome errado.
        var p = MontarVarios(
            new AniversarianteRow { CodUsuario = "1", Nome = "Teste", CodTipoTelefone = 8, Ddd = "21", Telefone = "21435447" });

        Assert.Single(p.Telefones);
        Assert.Null(p.Telefones[0].Rotulo);
        Assert.Equal("FIXO", p.Telefones[0].Tipo);
    }

    [Fact]
    public void Sem_nenhum_telefone_a_lista_fica_vazia()
    {
        var p = MontarVarios(new AniversarianteRow { CodUsuario = "1", Nome = "Teste" });

        Assert.Empty(p.Telefones);
    }

    [Fact]
    public void Espaco_duplo_do_cadastro_e_normalizado()
    {
        // O cargo 475 esta gravado como "Responsável  (Restaurante)".
        var p = MontarVarios(new AniversarianteRow
        {
            CodUsuario = "1",
            Nome = "Teste",
            Cargos = "Responsável  (Restaurante)",
        });

        Assert.Equal("Responsável (Restaurante)", p.Cargos);
    }
}
