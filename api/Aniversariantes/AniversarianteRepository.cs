using Dapper;

namespace AgendaApi.Aniversariantes;

public sealed class AniversarianteRepository(SagConnection sagConnection) : IAniversarianteRepository
{
    // =========================================================================
    //  FASE 1 — apenas o nome. Cargo, loja e telefone entram na fase 2:
    //  a query completa esta pronta em sql/05-fase2-enriquecimento.sql, com o
    //  passo a passo de ativacao no cabecalho daquele arquivo.
    //
    //  O FILTRO DE POPULACAO FICA, mesmo nesta fase. "Pessoa de loja" nao e uma
    //  tabela: sem os tres joins abaixo, a busca por data de nascimento
    //  devolveria ~8 pessoas/dia em vez de 0,89 — consumidores, os 6.312
    //  especificadores que a SPEC tirou do escopo, funcionarios do RH e as
    //  proprias lojas.
    //
    //  Pontos de schema que custaram caro e nao devem ser re-descobertos
    //  (detalhe em PLAN secao 0.2):
    //
    //   * Cod_Tipo_Unidade e coluna de casashopping10.dbo.BNP_USUARIO, nao de
    //     Apl_Cad. No SAG a loja TAMBEM e um usuario, e o tipo de unidade mora
    //     no cadastro dela. Apl_Cad.dbo.Tb_Cad_Loja nao existe.
    //
    //   * Em Tb_Cad_Loja_Lojista a pessoa e Cod_Lojista e a loja e Cod_Loja.
    //     Medido: nas 8.685 linhas em que os lados diferem, 821 tem cargo da
    //     RN1 no lado Cod_Lojista contra 24 no lado Cod_Loja. Cuidado ao
    //     amostrar: 5.478 das 14.162 linhas sao auto-referentes
    //     (Cod_Loja = Cod_Lojista), e um TOP sem ORDER BY cai nelas.
    //
    //   * BNP_USUARIOS_CLASSIFICACOES.COD_LOJA existe e e SEMPRE NULL para
    //     estes cargos (1038/1038). Parece ser o vinculo com a loja e nao e.
    //
    //  O DISTINCT substitui o agrupamento em C#: quem tem 2 cargos em 3 lojas
    //  geraria 6 linhas, e nesta fase todas sao identicas.
    // =========================================================================
    private const string Sql =
        """
        SELECT DISTINCT
            CAST(pessoa.COD_USUARIO AS NVARCHAR(50)) AS CodUsuario,
            pessoa.NOME                              AS Nome
        FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista ll
        INNER JOIN casashopping10.dbo.BNP_USUARIO pessoa
                ON  pessoa.COD_USUARIO = ll.Cod_Lojista
                AND pessoa.FLAG_CAD    = 1
        INNER JOIN casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES uc
                ON  uc.COD_USUARIO       = ll.Cod_Lojista
                AND uc.COD_CLASSIFICACAO IN @Cargos
        INNER JOIN casashopping10.dbo.BNP_USUARIO loja
                ON  loja.COD_USUARIO      = ll.Cod_Loja
                AND loja.FLAG_CAD         = 1
                AND loja.Cod_Tipo_Unidade = 2
        WHERE pessoa.Data_nascimento IS NOT NULL
          AND (
                (MONTH(pessoa.Data_nascimento) = @Mes1 AND DAY(pessoa.Data_nascimento) = @Dia1)
             OR (@Mes2 IS NOT NULL
                 AND MONTH(pessoa.Data_nascimento) = @Mes2
                 AND DAY(pessoa.Data_nascimento)   = @Dia2)
              )
          AND DATEDIFF(YEAR, pessoa.Data_nascimento, @Hoje) BETWEEN 16 AND 100
        ORDER BY pessoa.NOME
        """;

    public async Task<IReadOnlyList<AniversarianteRow>> BuscarDoDiaAsync(
        DateOnly hoje,
        IReadOnlyList<ParMesDia> pares,
        CancellationToken ct = default)
    {
        if (pares.Count == 0) return [];

        var segundo = pares.Count > 1 ? pares[1] : (ParMesDia?)null;

        // Todos os valores parametrizados. Nenhuma concatenacao de string em
        // SQL: o login de runtime e usr_cs_sag, que tem db_datawriter e EXECUTE
        // em toda a base legada (decisao D1), portanto o custo de uma injecao
        // aqui seria escrita em todos os bancos do SAG.
        var parametros = new
        {
            Cargos = Cargos.Codigos,
            Mes1 = pares[0].Mes,
            Dia1 = pares[0].Dia,
            Mes2 = segundo?.Mes,
            Dia2 = segundo?.Dia,
            Hoje = hoje.ToDateTime(TimeOnly.MinValue),
        };

        await using var conn = sagConnection.Create();

        var rows = await conn.QueryAsync<AniversarianteRow>(
            new CommandDefinition(Sql, parametros, commandTimeout: 15, cancellationToken: ct));

        return rows.AsList();
    }
}
