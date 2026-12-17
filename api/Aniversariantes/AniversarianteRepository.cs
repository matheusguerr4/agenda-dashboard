using Dapper;

namespace AgendaApi.Aniversariantes;

public sealed class AniversarianteRepository(SagConnection sagConnection) : IAniversarianteRepository
{
    // =========================================================================
    //  Populacao validada em 11/12/2026: 324 pessoas com data de nascimento,
    //  exatamente o numero registrado na SPEC. 303 sobrevivem ao filtro de
    //  idade da RN3.
    //
    //  Uma linha por PESSOA: cargos e lojas sao agregados em subconsulta
    //  correlacionada. A alternativa — join e agrupamento em C# — produzia
    //  produto cartesiano, porque cargo (casashopping10) e loja (Apl_Cad) nao
    //  tem par entre si: 2 cargos em 3 lojas davam 6 linhas.
    //
    //  ⚠️ STRING_AGG NAO FUNCIONA AQUI. O motor e SQL Server 2019, mas o banco
    //  casashopping10 e legado e esta num nivel de compatibilidade antigo, em
    //  que STRING_AGG e WITHIN GROUP nao existem. O sintoma e enganoso:
    //  "Incorrect syntax near '('" e erros nos aliases das subconsultas, nao
    //  "funcao desconhecida". Como o parse usa o compat level do banco da
    //  CONEXAO, e a connection string aponta Database=casashopping10, nao
    //  adianta a instancia ser 2019.
    //
    //  Dai o STUFF + FOR XML PATH, mesmo idioma do IntegracaoContatos — que
    //  escreveu assim por este exato motivo. O `, TYPE).value('.', ...)` vai
    //  alem do que eles fazem: sem ele, nome de loja com & vira &amp; na tela.
    //
    //  O DISTINCT fica no derivado porque a agregacao nao tem como deduplicar.
    //
    //  Pontos de schema que custaram caro e nao devem ser re-descobertos
    //  (detalhe em PLAN secao 0.2):
    //
    //   * Cod_Tipo_Unidade e coluna de casashopping10.dbo.BNP_USUARIO, nao de
    //     Apl_Cad. No SAG a loja TAMBEM e um usuario, e o tipo de unidade mora
    //     no cadastro dela. Apl_Cad.dbo.Tb_Cad_Loja nao existe.
    //
    //   * O nome do cargo vem de BNP_CLASSIFICACOES_NIVEL2.Desc_Classificacao_N2,
    //     ligado por Cod_Classificacao_N2 = BNP_USUARIOS_CLASSIFICACOES.COD_CLASSIFICACAO.
    //     Os dois nomes descrevem a MESMA chave em tabelas diferentes.
    //
    //   * Em Tb_Cad_Loja_Lojista a pessoa e Cod_Lojista e a loja e Cod_Loja.
    //     Cuidado ao amostrar: 5.478 das 14.162 linhas sao auto-referentes
    //     (Cod_Loja = Cod_Lojista), e um TOP sem ORDER BY cai nelas.
    //
    //   * BNP_USUARIOS_CLASSIFICACOES.COD_LOJA existe e e SEMPRE NULL para
    //     estes cargos. Parece ser o vinculo com a loja e nao e.
    //
    //  DOIS FILTROS MEDIDOS E DELIBERADAMENTE NAO APLICADOS:
    //
    //   * COD_CONFERENCIA = 1 — usado em todas as queries do IntegracaoContatos.
    //     Medido: cortaria 24 das 303 pessoas. Como a populacao sem ele bate
    //     exatamente nas 324 da SPEC, o filtro nao faz parte desta definicao.
    //
    //   * St_Classificacao_N2 = 1 — usado pelo IntegracaoContatos para excluir
    //     cargo extinto. Medido: os 8 codigos da RN1 estao ativos. Filtro inocuo.
    // =========================================================================
    private const string Sql =
        """
        SELECT
            CAST(pessoa.COD_USUARIO AS NVARCHAR(50)) AS CodUsuario,
            pessoa.NOME                              AS Nome,

            STUFF((
                SELECT ' | ' + c.Cargo
                FROM (
                    SELECT DISTINCT n2.Desc_Classificacao_N2 AS Cargo
                    FROM casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES uc
                    INNER JOIN casashopping10.dbo.BNP_CLASSIFICACOES_NIVEL2 n2
                            ON n2.Cod_Classificacao_N2 = uc.COD_CLASSIFICACAO
                    WHERE uc.COD_USUARIO = pessoa.COD_USUARIO
                      AND n2.Cod_Classificacao_N2 IN @Cargos
                ) c
                ORDER BY c.Cargo
                FOR XML PATH(''), TYPE
            ).value('.', 'nvarchar(max)'), 1, 3, '') AS Cargos,

            STUFF((
                SELECT ' | ' + l.Loja
                FROM (
                    SELECT DISTINCT loja.NOME AS Loja
                    FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista ll
                    INNER JOIN casashopping10.dbo.BNP_USUARIO loja
                            ON  loja.COD_USUARIO      = ll.Cod_Loja
                            AND loja.FLAG_CAD         = 1
                            AND loja.Cod_Tipo_Unidade = 2
                    WHERE ll.Cod_Lojista = pessoa.COD_USUARIO
                ) l
                ORDER BY l.Loja
                FOR XML PATH(''), TYPE
            ).value('.', 'nvarchar(max)'), 1, 3, '') AS Lojas,

            tel.DddCelular,     tel.Celular,
            tel.DddComercial,   tel.Comercial,
            tel.DddResidencial, tel.Residencial

        FROM casashopping10.dbo.BNP_USUARIO pessoa

        OUTER APPLY (
            SELECT
                MAX(CASE WHEN t.Cod_Tipo_Telefone = 1 THEN t.Txt_DDD      END) AS DddCelular,
                MAX(CASE WHEN t.Cod_Tipo_Telefone = 1 THEN t.Txt_Telefone END) AS Celular,
                MAX(CASE WHEN t.Cod_Tipo_Telefone = 2 THEN t.Txt_DDD      END) AS DddComercial,
                MAX(CASE WHEN t.Cod_Tipo_Telefone = 2 THEN t.Txt_Telefone END) AS Comercial,
                MAX(CASE WHEN t.Cod_Tipo_Telefone = 3 THEN t.Txt_DDD      END) AS DddResidencial,
                MAX(CASE WHEN t.Cod_Tipo_Telefone = 3 THEN t.Txt_Telefone END) AS Residencial
            FROM casashopping10.dbo.BNP_USUARIOS_TELEFONES t
            WHERE t.Cod_Usuario       = pessoa.COD_USUARIO
              AND t.Cod_Tipo_Telefone IN (1, 2, 3)
        ) tel

        WHERE pessoa.FLAG_CAD = 1
          AND pessoa.Data_nascimento IS NOT NULL
          AND EXISTS (
                SELECT 1
                FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista ll
                INNER JOIN casashopping10.dbo.BNP_USUARIO loja
                        ON  loja.COD_USUARIO      = ll.Cod_Loja
                        AND loja.FLAG_CAD         = 1
                        AND loja.Cod_Tipo_Unidade = 2
                WHERE ll.Cod_Lojista = pessoa.COD_USUARIO
              )
          AND EXISTS (
                SELECT 1
                FROM casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES uc
                WHERE uc.COD_USUARIO       = pessoa.COD_USUARIO
                  AND uc.COD_CLASSIFICACAO IN @Cargos
              )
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
