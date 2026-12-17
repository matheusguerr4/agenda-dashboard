-- =============================================================================
-- QUERY DO PAINEL — pessoas de loja aniversariantes do dia
--
-- Espelho de api/Aniversariantes/AniversarianteRepository.cs. Os dois andam
-- juntos: ao mexer em um, mexer no outro.
--
-- Populacao validada em 11/12/2026: 324 pessoas com data de nascimento,
-- exatamente o numero registrado na SPEC. 303 sobrevivem ao filtro de idade
-- da RN3. Media de 0,83 pessoa/dia, com 46,7% dos dias vazios.
--
-- ⚠️ NAO TROCAR O STUFF + FOR XML PATH POR STRING_AGG.
--
-- Parece codigo datado — nao e. O motor e SQL Server 2019, mas casashopping10
-- e um banco legado num nivel de compatibilidade antigo, onde STRING_AGG e
-- WITHIN GROUP nao existem. Como o parse usa o compat level do banco da
-- CONEXAO, e a connection string aponta Database=casashopping10, a versao da
-- instancia nao ajuda.
--
-- O sintoma engana: o SQL Server reporta "Incorrect syntax near '('" e erros
-- nos aliases das subconsultas, nao "funcao desconhecida".
--
-- O `, TYPE).value('.', 'nvarchar(max)')` tambem e obrigatorio: sem ele, nome
-- de loja com & sai como &amp; na tela.
--
-- ESTRUTURA (ver PLAN secao 0.2):
--   Cod_Tipo_Unidade  esta em casashopping10.dbo.BNP_USUARIO — no SAG a loja
--                     tambem e usuario. Nao existe em Apl_Cad.
--   nome da loja      loja.NOME em BNP_USUARIO
--   nome do cargo     BNP_CLASSIFICACOES_NIVEL2.Desc_Classificacao_N2,
--                     ligado por Cod_Classificacao_N2 = COD_CLASSIFICACAO
--   vinculo           Tb_Cad_Loja_Lojista: pessoa = Cod_Lojista, loja = Cod_Loja
--
-- DOIS FILTROS MEDIDOS E DELIBERADAMENTE NAO APLICADOS:
--   COD_CONFERENCIA = 1     cortaria 24 das 303 pessoas. A populacao sem ele
--                           bate exatamente nas 324 da SPEC.
--   St_Classificacao_N2 = 1 os 8 cargos da RN1 estao ativos. Filtro inocuo.
-- =============================================================================

DECLARE @Hoje date = CAST(GETDATE() AS date);  -- em producao vem da Lambda, em America/Sao_Paulo
DECLARE @Mes1 int = MONTH(@Hoje), @Dia1 int = DAY(@Hoje);
DECLARE @Mes2 int = NULL,         @Dia2 int = NULL;

-- RN4 — em 28/02 de ano nao bissexto, incluir tambem os nascidos em 29/02
IF @Mes1 = 2 AND @Dia1 = 28 AND ISDATE(CONCAT(YEAR(@Hoje), '-02-29')) = 0
BEGIN
    SET @Mes2 = 2;
    SET @Dia2 = 29;
END

SELECT
    CAST(pessoa.COD_USUARIO AS NVARCHAR(50)) AS CodUsuario,
    pessoa.NOME                              AS Nome,

    -- C4 — todos os cargos, nome vindo do cadastro
    STUFF((
        SELECT ' | ' + c.Cargo
        FROM (
            SELECT DISTINCT n2.Desc_Classificacao_N2 AS Cargo
            FROM casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES uc
            INNER JOIN casashopping10.dbo.BNP_CLASSIFICACOES_NIVEL2 n2
                    ON n2.Cod_Classificacao_N2 = uc.COD_CLASSIFICACAO
            WHERE uc.COD_USUARIO = pessoa.COD_USUARIO
              AND n2.Cod_Classificacao_N2 IN (448, 449, 450, 451, 472, 473, 474, 475)
        ) c
        ORDER BY c.Cargo
        FOR XML PATH(''), TYPE
    ).value('.', 'nvarchar(max)'), 1, 3, '') AS Cargos,

    -- C3 — todas as lojas vinculadas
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

    -- RN5 — os tres telefones vao crus para a aplicacao.
    -- Nao resolvemos a precedencia aqui com TOP 1: se o slot de celular tiver
    -- valor invalido, o C# precisa poder cair para o comercial.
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

WHERE pessoa.FLAG_CAD = 1                                               -- RN1
  AND pessoa.Data_nascimento IS NOT NULL

  -- RN1 — tem vinculo com ao menos uma LOJA (Cod_Tipo_Unidade = 2).
  -- EXISTS em vez de JOIN: populacao e predicado, nao fonte de colunas.
  AND EXISTS (
        SELECT 1
        FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista ll
        INNER JOIN casashopping10.dbo.BNP_USUARIO loja
                ON  loja.COD_USUARIO      = ll.Cod_Loja
                AND loja.FLAG_CAD         = 1
                AND loja.Cod_Tipo_Unidade = 2
        WHERE ll.Cod_Lojista = pessoa.COD_USUARIO
      )

  -- RN1/RN2 — lista fechada de 8 cargos. Nunca por hierarquia: a hierarquia 51
  -- mistura cargos reais com listas de mala direta.
  AND EXISTS (
        SELECT 1
        FROM casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES uc
        WHERE uc.COD_USUARIO       = pessoa.COD_USUARIO
          AND uc.COD_CLASSIFICACAO IN (448, 449, 450, 451, 472, 473, 474, 475)
      )

  AND (
        (MONTH(pessoa.Data_nascimento) = @Mes1 AND DAY(pessoa.Data_nascimento) = @Dia1)
     OR (@Mes2 IS NOT NULL
         AND MONTH(pessoa.Data_nascimento) = @Mes2
         AND DAY(pessoa.Data_nascimento)   = @Dia2)                     -- RN4
      )
  AND DATEDIFF(YEAR, pessoa.Data_nascimento, @Hoje) BETWEEN 16 AND 100  -- RN3

ORDER BY pessoa.NOME;
