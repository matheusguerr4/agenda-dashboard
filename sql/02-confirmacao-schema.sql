-- =============================================================================
-- TASK 2 (bloqueante) — confirmar S1..S4 e medir a RN3
--
-- As 4 incognitas estao documentadas em PLAN.md secao 0.2 e marcadas com ⚠️ em
-- api/Aniversariantes/AniversarianteRepository.cs. Confirmado isso, o unico
-- ponto a editar no codigo e a const Sql daquele arquivo.
-- =============================================================================

-- ---------------------------------------------------------------------------
-- S1 — existe Txt_DDD em BNP_USUARIOS_TELEFONES?
-- S2 — qual coluna carrega os codigos 448-475?
-- ---------------------------------------------------------------------------
SELECT TABLE_NAME, COLUMN_NAME, DATA_TYPE, CHARACTER_MAXIMUM_LENGTH
FROM casashopping10.INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME IN ('BNP_USUARIOS_TELEFONES', 'BNP_USUARIOS_CLASSIFICACOES')
ORDER BY TABLE_NAME, ORDINAL_POSITION;

-- S2, teste empirico: qual das duas colunas realmente contem os 8 cargos da RN1?
-- A que devolver linhas e a correta. Se as duas devolverem, comparar as
-- contagens com as 324 pessoas esperadas.
SELECT 'COD_CLASSIFICACAO' AS coluna, COUNT(DISTINCT COD_USUARIO) AS pessoas
FROM casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES
WHERE COD_CLASSIFICACAO IN (448, 449, 450, 451, 472, 473, 474, 475);
-- Repetir trocando a coluna por Cod_Classificacao_N2 (se ela existir no
-- resultado da consulta de schema acima).

-- ---------------------------------------------------------------------------
-- S3 — nome da tabela de lojas, com Cod_Tipo_Unidade e o nome fantasia
-- ---------------------------------------------------------------------------
SELECT TABLE_NAME
FROM Apl_Cad.INFORMATION_SCHEMA.TABLES
WHERE TABLE_NAME LIKE 'Tb_Cad_Loja%'
ORDER BY TABLE_NAME;

SELECT TABLE_NAME, COLUMN_NAME, DATA_TYPE
FROM Apl_Cad.INFORMATION_SCHEMA.COLUMNS
WHERE COLUMN_NAME IN ('Cod_Tipo_Unidade', 'Cod_Loja', 'Cod_Lojista')
   OR COLUMN_NAME LIKE '%Fantasia%'
   OR COLUMN_NAME LIKE '%Nome%'
ORDER BY TABLE_NAME, ORDINAL_POSITION;

-- ---------------------------------------------------------------------------
-- S4 — qual lado de Tb_Cad_Loja_Lojista e a pessoa?
--
-- Hipotese: pessoa = Cod_Lojista, loja = Cod_Loja. O teste: o lado "pessoa"
-- deve cruzar com BNP_USUARIO de pessoa fisica e ter classificacao de cargo;
-- o lado "loja" deve ter Cod_Tipo_Unidade.
-- O CW-77 registrou o risco de Cod_Loja nao corresponder a um COD_USUARIO valido.
-- ---------------------------------------------------------------------------
SELECT TOP 20
    LL.Cod_Loja,
    LL.Cod_Lojista,
    (SELECT COUNT(*) FROM casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES C
      WHERE C.COD_USUARIO = LL.Cod_Lojista
        AND C.COD_CLASSIFICACAO IN (448,449,450,451,472,473,474,475)) AS cargos_no_lojista,
    (SELECT COUNT(*) FROM casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES C
      WHERE C.COD_USUARIO = LL.Cod_Loja
        AND C.COD_CLASSIFICACAO IN (448,449,450,451,472,473,474,475)) AS cargos_na_loja
FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista LL;

-- ---------------------------------------------------------------------------
-- RN3 — qualidade das datas na populacao EM ESCOPO
--
-- A SPEC registra explicitamente que isso nao foi medido nas 324 pessoas de
-- loja: a evidencia de dado sujo (buckets 1900/1910, datas futuras ate 2056)
-- veio da base de especificadores. Medir antes de confiar no filtro 16-100.
-- ---------------------------------------------------------------------------
SELECT YEAR(P.Data_nascimento) AS ano_nascimento, COUNT(*) AS pessoas
FROM casashopping10.dbo.BNP_USUARIO P
JOIN casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES CL
       ON CL.COD_USUARIO = P.COD_USUARIO
      AND CL.COD_CLASSIFICACAO IN (448, 449, 450, 451, 472, 473, 474, 475)
WHERE P.FLAG_CAD = 1
  AND P.Data_nascimento IS NOT NULL
GROUP BY YEAR(P.Data_nascimento)
ORDER BY ano_nascimento;
