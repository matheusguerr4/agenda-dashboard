-- =============================================================================
-- VALIDACAO FINAL — a query fecha nas 324 pessoas que a SPEC validou?
--
-- Mesma query de 03-aniversariantes.sql, sem o filtro de dia/mes. E o unico
-- teste que falta: se o bloco A devolver ~324, a query esta correta e a task 3
-- esta concluida.
--
-- Referencia da SPEC: "Validado em producao: 324 pessoas com data de
-- nascimento, ~0,89/dia."
-- =============================================================================

-- ---------------------------------------------------------------------------
-- A. ★ O NUMERO ★  — populacao total, com e sem o filtro de idade da RN3
-- ---------------------------------------------------------------------------
SELECT
    COUNT(DISTINCT pessoa.COD_USUARIO) AS pessoas_total,
    COUNT(DISTINCT CASE
            WHEN DATEDIFF(YEAR, pessoa.Data_nascimento, CAST(GETDATE() AS date)) BETWEEN 16 AND 100
            THEN pessoa.COD_USUARIO END) AS pessoas_na_faixa_16_100
FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista ll
INNER JOIN casashopping10.dbo.BNP_USUARIO pessoa
        ON  pessoa.COD_USUARIO = ll.Cod_Lojista
        AND pessoa.FLAG_CAD    = 1
INNER JOIN casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES uc
        ON uc.COD_USUARIO = ll.Cod_Lojista
INNER JOIN casashopping10.dbo.BNP_CLASSIFICACOES_NIVEL2 n2
        ON  n2.Cod_Classificacao_N2 = uc.COD_CLASSIFICACAO
        AND n2.Cod_Classificacao_N2 IN (448, 449, 450, 451, 472, 473, 474, 475)
INNER JOIN casashopping10.dbo.BNP_USUARIO loja
        ON  loja.COD_USUARIO      = ll.Cod_Loja
        AND loja.FLAG_CAD         = 1
        AND loja.Cod_Tipo_Unidade = 2
WHERE pessoa.Data_nascimento IS NOT NULL;
GO

-- ---------------------------------------------------------------------------
-- B. Media diaria esperada — a SPEC diz ~0,89/dia e painel vazio em ~41% dos dias
-- ---------------------------------------------------------------------------
WITH PorDia AS (
    SELECT
        MONTH(pessoa.Data_nascimento) AS mes,
        DAY(pessoa.Data_nascimento)   AS dia,
        COUNT(DISTINCT pessoa.COD_USUARIO) AS pessoas
    FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista ll
    INNER JOIN casashopping10.dbo.BNP_USUARIO pessoa
            ON  pessoa.COD_USUARIO = ll.Cod_Lojista
            AND pessoa.FLAG_CAD    = 1
    INNER JOIN casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES uc
            ON uc.COD_USUARIO = ll.Cod_Lojista
    INNER JOIN casashopping10.dbo.BNP_CLASSIFICACOES_NIVEL2 n2
            ON  n2.Cod_Classificacao_N2 = uc.COD_CLASSIFICACAO
            AND n2.Cod_Classificacao_N2 IN (448, 449, 450, 451, 472, 473, 474, 475)
    INNER JOIN casashopping10.dbo.BNP_USUARIO loja
            ON  loja.COD_USUARIO      = ll.Cod_Loja
            AND loja.FLAG_CAD         = 1
            AND loja.Cod_Tipo_Unidade = 2
    WHERE pessoa.Data_nascimento IS NOT NULL
      AND DATEDIFF(YEAR, pessoa.Data_nascimento, CAST(GETDATE() AS date)) BETWEEN 16 AND 100
    GROUP BY MONTH(pessoa.Data_nascimento), DAY(pessoa.Data_nascimento)
)
SELECT
    COUNT(*)                        AS dias_do_ano_com_aniversariante,
    366 - COUNT(*)                  AS dias_vazios,
    CAST(100.0 * (366 - COUNT(*)) / 366 AS DECIMAL(5,1)) AS pct_dias_vazios,
    SUM(pessoas)                    AS total_pessoas,
    CAST(SUM(pessoas) / 366.0 AS DECIMAL(5,2)) AS media_por_dia
FROM PorDia;
GO

-- ---------------------------------------------------------------------------
-- C. CA3 e CA4 — pessoas com multiplas lojas e multiplos cargos
--    Precisamos de pelo menos um caso de cada para validar o aceite.
--    A SPEC cita Alexandre Pazzini com 3 lojas.
-- ---------------------------------------------------------------------------
SELECT TOP 15
    pessoa.NOME,
    MONTH(pessoa.Data_nascimento) AS mes,
    DAY(pessoa.Data_nascimento)   AS dia,
    COUNT(DISTINCT loja.NOME)                 AS lojas,
    COUNT(DISTINCT n2.Desc_Classificacao_N2)  AS cargos
FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista ll
INNER JOIN casashopping10.dbo.BNP_USUARIO pessoa
        ON  pessoa.COD_USUARIO = ll.Cod_Lojista
        AND pessoa.FLAG_CAD    = 1
INNER JOIN casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES uc
        ON uc.COD_USUARIO = ll.Cod_Lojista
INNER JOIN casashopping10.dbo.BNP_CLASSIFICACOES_NIVEL2 n2
        ON  n2.Cod_Classificacao_N2 = uc.COD_CLASSIFICACAO
        AND n2.Cod_Classificacao_N2 IN (448, 449, 450, 451, 472, 473, 474, 475)
INNER JOIN casashopping10.dbo.BNP_USUARIO loja
        ON  loja.COD_USUARIO      = ll.Cod_Loja
        AND loja.FLAG_CAD         = 1
        AND loja.Cod_Tipo_Unidade = 2
WHERE pessoa.Data_nascimento IS NOT NULL
  AND DATEDIFF(YEAR, pessoa.Data_nascimento, CAST(GETDATE() AS date)) BETWEEN 16 AND 100
GROUP BY pessoa.COD_USUARIO, pessoa.NOME, pessoa.Data_nascimento
HAVING COUNT(DISTINCT loja.NOME) > 1 OR COUNT(DISTINCT n2.Desc_Classificacao_N2) > 1
ORDER BY lojas DESC, cargos DESC, pessoa.NOME;
GO

-- ---------------------------------------------------------------------------
-- D. Amostra crua do que o painel vai renderizar
--    Escolha um mes/dia do bloco C e veja a saida exata da query de producao.
-- ---------------------------------------------------------------------------
DECLARE @Mes int = 1, @Dia int = 1;   -- <<< ajuste para um dia com gente

SELECT
    pessoa.NOME              AS Nome,
    n2.Desc_Classificacao_N2 AS Cargo,
    loja.NOME                AS Loja,
    tel.Txt_DDD              AS Ddd,
    tel.Txt_Telefone         AS Telefone,
    tel.Cod_Tipo_Telefone    AS TipoTelefoneSag
FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista ll
INNER JOIN casashopping10.dbo.BNP_USUARIO pessoa
        ON  pessoa.COD_USUARIO = ll.Cod_Lojista
        AND pessoa.FLAG_CAD    = 1
INNER JOIN casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES uc
        ON uc.COD_USUARIO = ll.Cod_Lojista
INNER JOIN casashopping10.dbo.BNP_CLASSIFICACOES_NIVEL2 n2
        ON  n2.Cod_Classificacao_N2 = uc.COD_CLASSIFICACAO
        AND n2.Cod_Classificacao_N2 IN (448, 449, 450, 451, 472, 473, 474, 475)
INNER JOIN casashopping10.dbo.BNP_USUARIO loja
        ON  loja.COD_USUARIO      = ll.Cod_Loja
        AND loja.FLAG_CAD         = 1
        AND loja.Cod_Tipo_Unidade = 2
LEFT JOIN casashopping10.dbo.BNP_USUARIOS_TELEFONES tel
        ON  tel.Cod_Usuario       = ll.Cod_Lojista
        AND tel.Cod_Tipo_Telefone IN (1, 2, 3)
WHERE pessoa.Data_nascimento IS NOT NULL
  AND MONTH(pessoa.Data_nascimento) = @Mes
  AND DAY(pessoa.Data_nascimento)   = @Dia
  AND DATEDIFF(YEAR, pessoa.Data_nascimento, CAST(GETDATE() AS date)) BETWEEN 16 AND 100
ORDER BY pessoa.NOME;
GO

-- ---------------------------------------------------------------------------
-- E. COD_CONFERENCIA — filtro usado pelo IntegracaoContatos, ausente aqui
--
-- As duas queries daquele worker (LojistasQuery e FuncionariosQuery) filtram
-- U.COD_CONFERENCIA = 1. Nem a SPEC nem o IntegracaoCRM mencionam essa coluna,
-- e nao ha documentacao dela no repositorio.
--
-- Se o numero com o filtro ficar perto de 324 e o sem filtro bem acima, a
-- coluna faz parte da definicao de cadastro valido e deve entrar na RN1.
-- Se a diferenca for pequena ou nula, ignorar.
-- ---------------------------------------------------------------------------
SELECT
    pessoa.COD_CONFERENCIA,
    COUNT(DISTINCT pessoa.COD_USUARIO) AS pessoas
FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista ll
INNER JOIN casashopping10.dbo.BNP_USUARIO pessoa
        ON  pessoa.COD_USUARIO = ll.Cod_Lojista
        AND pessoa.FLAG_CAD    = 1
INNER JOIN casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES uc
        ON  uc.COD_USUARIO       = ll.Cod_Lojista
        AND uc.COD_CLASSIFICACAO IN (448, 449, 450, 451, 472, 473, 474, 475)
INNER JOIN casashopping10.dbo.BNP_USUARIO loja
        ON  loja.COD_USUARIO      = ll.Cod_Loja
        AND loja.FLAG_CAD         = 1
        AND loja.Cod_Tipo_Unidade = 2
WHERE pessoa.Data_nascimento IS NOT NULL
  AND DATEDIFF(YEAR, pessoa.Data_nascimento, CAST(GETDATE() AS date)) BETWEEN 16 AND 100
GROUP BY pessoa.COD_CONFERENCIA
ORDER BY pessoas DESC;
GO

-- ---------------------------------------------------------------------------
-- F. Algum dos 8 cargos da RN1 esta inativo?
--
-- O IntegracaoContatos filtra St_Classificacao_N2 = 1. A doc do SSO registra
-- que a classificacao 459 esta inativa e mesmo assim era usada num hardcode do
-- ASP legado — ou seja, codigo morto circulando.
--
-- Se todos os 8 vierem com St_Classificacao_N2 = 1, o filtro e irrelevante
-- para nos e nao entra na query. Se algum vier 0, o card exibiria um cargo
-- extinto e precisamos decidir com o PO.
-- ---------------------------------------------------------------------------
SELECT
    n2.Cod_Classificacao_N2  AS codigo,
    n2.Desc_Classificacao_N2 AS cargo,
    n2.St_Classificacao_N2   AS ativo,
    n2.Cod_Hierarquia        AS hierarquia
FROM casashopping10.dbo.BNP_CLASSIFICACOES_NIVEL2 n2
WHERE n2.Cod_Classificacao_N2 IN (448, 449, 450, 451, 472, 473, 474, 475)
ORDER BY n2.Cod_Classificacao_N2;
GO
