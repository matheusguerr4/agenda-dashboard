-- =============================================================================
-- DIAGNOSTICO — por que uma pessoa especifica nao aparece no painel
--
-- Testa cada filtro da RN1/RN3/RN4 isoladamente e diz qual reprova.
-- Ajuste @Cod abaixo e rode. Nao altera nada.
-- =============================================================================

DECLARE @Cod  int  = 145051;              -- <<< codigo do usuario a investigar
DECLARE @Hoje date = CAST(GETDATE() AS date);

-- ---------------------------------------------------------------------------
-- 1. O cadastro da pessoa
--    FLAG_CAD tem que ser 1, e a data de nascimento tem que casar com hoje.
-- ---------------------------------------------------------------------------
SELECT
    u.COD_USUARIO,
    u.NOME,
    u.FLAG_CAD,
    u.TIPO_USUARIO,
    u.Cod_Tipo_Unidade,
    u.Data_nascimento,
    MONTH(u.Data_nascimento) AS mes_nasc,
    DAY(u.Data_nascimento)   AS dia_nasc,
    DATEDIFF(YEAR, u.Data_nascimento, @Hoje) AS idade_calculada,
    CASE WHEN u.FLAG_CAD = 1 THEN 'OK' ELSE 'REPROVA — FLAG_CAD <> 1' END AS teste_flag_cad,
    CASE WHEN u.Data_nascimento IS NULL THEN 'REPROVA — sem data de nascimento'
         WHEN MONTH(u.Data_nascimento) = MONTH(@Hoje) AND DAY(u.Data_nascimento) = DAY(@Hoje) THEN 'OK'
         ELSE 'REPROVA — nao faz aniversario hoje' END AS teste_data,
    CASE WHEN DATEDIFF(YEAR, u.Data_nascimento, @Hoje) BETWEEN 16 AND 100 THEN 'OK'
         ELSE 'REPROVA — fora da faixa 16-100 da RN3' END AS teste_idade
FROM casashopping10.dbo.BNP_USUARIO u
WHERE u.COD_USUARIO = @Cod;
GO

DECLARE @Cod int = 145051;   -- repetir: cada batch tem escopo proprio

-- ---------------------------------------------------------------------------
-- 2. As classificacoes da pessoa
--    Tem que existir ao menos uma na lista fechada da RN1.
--    A coluna "na_lista_rn1" mostra quais contam.
-- ---------------------------------------------------------------------------
SELECT
    uc.COD_CLASSIFICACAO,
    n2.Desc_Classificacao_N2 AS cargo,
    n2.St_Classificacao_N2   AS ativo,
    n2.Cod_Hierarquia        AS hierarquia,
    CASE WHEN uc.COD_CLASSIFICACAO IN (448,449,450,451,472,473,474,475)
         THEN 'SIM — conta para a RN1' ELSE 'nao' END AS na_lista_rn1
FROM casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES uc
LEFT JOIN casashopping10.dbo.BNP_CLASSIFICACOES_NIVEL2 n2
       ON n2.Cod_Classificacao_N2 = uc.COD_CLASSIFICACAO
WHERE uc.COD_USUARIO = @Cod
ORDER BY uc.COD_CLASSIFICACAO;
GO

DECLARE @Cod int = 145051;

-- ---------------------------------------------------------------------------
-- 3. ★ O VINCULO COM A LOJA — a causa mais provavel ★
--
-- Em Tb_Cad_Loja_Lojista a PESSOA e Cod_Lojista e a LOJA e Cod_Loja.
-- Se o vinculo foi gravado invertido (a pessoa no campo Cod_Loja), ela nao
-- aparece. Esta consulta olha os DOIS lados.
--
-- E a loja ligada precisa ter FLAG_CAD = 1 e Cod_Tipo_Unidade = 2.
-- Medido na populacao: tipo 1 = Loja, 3 = Salas, 4 = Deposito — so o tipo 2
-- entra na RN1.
-- ---------------------------------------------------------------------------
SELECT
    'pessoa esta em Cod_Lojista (CORRETO)' AS lado,
    ll.Cod_Relacionamento,
    ll.Cod_Lojista,
    ll.Cod_Loja,
    loja.NOME             AS nome_da_loja,
    loja.FLAG_CAD         AS loja_flag_cad,
    loja.Cod_Tipo_Unidade AS loja_tipo_unidade,
    CASE WHEN loja.COD_USUARIO IS NULL THEN 'REPROVA — Cod_Loja nao existe em BNP_USUARIO'
         WHEN loja.FLAG_CAD <> 1 THEN 'REPROVA — loja com FLAG_CAD <> 1'
         WHEN loja.Cod_Tipo_Unidade <> 2 OR loja.Cod_Tipo_Unidade IS NULL
              THEN 'REPROVA — loja nao e Cod_Tipo_Unidade = 2'
         ELSE 'OK' END AS veredito
FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista ll
LEFT JOIN casashopping10.dbo.BNP_USUARIO loja ON loja.COD_USUARIO = ll.Cod_Loja
WHERE ll.Cod_Lojista = @Cod

UNION ALL

SELECT
    'pessoa esta em Cod_Loja (INVERTIDO — nao conta)' AS lado,
    ll.Cod_Relacionamento,
    ll.Cod_Lojista,
    ll.Cod_Loja,
    outro.NOME             AS nome_da_loja,
    outro.FLAG_CAD         AS loja_flag_cad,
    outro.Cod_Tipo_Unidade AS loja_tipo_unidade,
    'REPROVA — vinculo gravado ao contrario' AS veredito
FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista ll
LEFT JOIN casashopping10.dbo.BNP_USUARIO outro ON outro.COD_USUARIO = ll.Cod_Lojista
WHERE ll.Cod_Loja = @Cod;
GO

DECLARE @Cod  int  = 145051;
DECLARE @Hoje date = CAST(GETDATE() AS date);

-- ---------------------------------------------------------------------------
-- 4. Veredito consolidado — cada gate da query de producao, em uma linha
-- ---------------------------------------------------------------------------
SELECT
    CASE WHEN EXISTS (SELECT 1 FROM casashopping10.dbo.BNP_USUARIO u
                       WHERE u.COD_USUARIO = @Cod AND u.FLAG_CAD = 1)
         THEN 'OK' ELSE 'REPROVA' END AS gate_1_flag_cad,

    CASE WHEN EXISTS (SELECT 1 FROM casashopping10.dbo.BNP_USUARIO u
                       WHERE u.COD_USUARIO = @Cod
                         AND u.Data_nascimento IS NOT NULL
                         AND MONTH(u.Data_nascimento) = MONTH(@Hoje)
                         AND DAY(u.Data_nascimento)   = DAY(@Hoje))
         THEN 'OK' ELSE 'REPROVA' END AS gate_2_aniversario_hoje,

    CASE WHEN EXISTS (SELECT 1 FROM casashopping10.dbo.BNP_USUARIO u
                       WHERE u.COD_USUARIO = @Cod
                         AND DATEDIFF(YEAR, u.Data_nascimento, @Hoje) BETWEEN 16 AND 100)
         THEN 'OK' ELSE 'REPROVA' END AS gate_3_idade_16_100,

    CASE WHEN EXISTS (SELECT 1 FROM casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES uc
                       WHERE uc.COD_USUARIO = @Cod
                         AND uc.COD_CLASSIFICACAO IN (448,449,450,451,472,473,474,475))
         THEN 'OK' ELSE 'REPROVA' END AS gate_4_cargo_da_rn1,

    CASE WHEN EXISTS (SELECT 1
                      FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista ll
                      INNER JOIN casashopping10.dbo.BNP_USUARIO loja
                              ON  loja.COD_USUARIO      = ll.Cod_Loja
                              AND loja.FLAG_CAD         = 1
                              AND loja.Cod_Tipo_Unidade = 2
                      WHERE ll.Cod_Lojista = @Cod)
         THEN 'OK' ELSE 'REPROVA' END AS gate_5_loja_tipo_2;
GO
