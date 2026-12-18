-- =============================================================================
-- DESCOBERTA — os 11 tipos de telefone do cadastro
--
-- A tela de cadastro oferece: Celular, Comercial, Residencial, Fax, Recado,
-- Internacional, Portal, Escritorio, Matriz, Fabrica, Outros.
--
-- Todo o codigo do ecossistema (CasaWork, IntegracaoCRM, IntegracaoContatos e
-- este painel) assume apenas 1 = Celular, 2 = Comercial, 3 = Residencial, e
-- descarta o resto. Ninguem documentou os demais codigos.
--
-- Precisamos saber: quais codigos existem, o que cada um significa, e quais
-- fazem sentido num painel de contato de relacionamento (Fax nao; Escritorio
-- provavelmente sim).
-- =============================================================================

-- ---------------------------------------------------------------------------
-- 1. Existe tabela de dominio dos tipos?
-- ---------------------------------------------------------------------------
SELECT TABLE_CATALOG, TABLE_NAME
FROM casashopping10.INFORMATION_SCHEMA.TABLES
WHERE TABLE_NAME LIKE '%TIPO%TELEFONE%'
   OR TABLE_NAME LIKE '%TELEFONE%TIPO%'
UNION ALL
SELECT TABLE_CATALOG, TABLE_NAME
FROM Aux_Referencias.INFORMATION_SCHEMA.TABLES
WHERE TABLE_NAME LIKE '%TELEFONE%'
   OR TABLE_NAME LIKE '%TIPO%';
GO

-- ---------------------------------------------------------------------------
-- 2. Que codigos realmente aparecem, e com que volume
--    Restrito a populacao do painel — e o que importa para a decisao.
-- ---------------------------------------------------------------------------
SELECT
    t.Cod_Tipo_Telefone,
    COUNT(*)                        AS telefones,
    COUNT(DISTINCT t.Cod_Usuario)   AS pessoas,
    MIN(t.Txt_DDD + ' ' + t.Txt_Telefone) AS exemplo
FROM casashopping10.dbo.BNP_USUARIOS_TELEFONES t
WHERE EXISTS (
        SELECT 1
        FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista ll
        INNER JOIN casashopping10.dbo.BNP_USUARIO loja
                ON  loja.COD_USUARIO      = ll.Cod_Loja
                AND loja.FLAG_CAD         = 1
                AND loja.Cod_Tipo_Unidade = 2
        WHERE ll.Cod_Lojista = t.Cod_Usuario
      )
  AND EXISTS (
        SELECT 1
        FROM casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES uc
        WHERE uc.COD_USUARIO       = t.Cod_Usuario
          AND uc.COD_CLASSIFICACAO IN (448,449,450,451,472,473,474,475)
      )
GROUP BY t.Cod_Tipo_Telefone
ORDER BY t.Cod_Tipo_Telefone;
GO

-- ---------------------------------------------------------------------------
-- 3. Quantas pessoas tem MAIS DE UM telefone do mesmo tipo
--    E o caso que o MAX(CASE WHEN ...) esconde hoje: dois celulares entram,
--    um sai.
-- ---------------------------------------------------------------------------
SELECT
    t.Cod_Tipo_Telefone,
    COUNT(*) AS pessoas_com_mais_de_um_desse_tipo
FROM (
    SELECT t.Cod_Usuario, t.Cod_Tipo_Telefone, COUNT(*) AS qtd
    FROM casashopping10.dbo.BNP_USUARIOS_TELEFONES t
    WHERE EXISTS (
            SELECT 1
            FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista ll
            INNER JOIN casashopping10.dbo.BNP_USUARIO loja
                    ON  loja.COD_USUARIO      = ll.Cod_Loja
                    AND loja.FLAG_CAD         = 1
                    AND loja.Cod_Tipo_Unidade = 2
            WHERE ll.Cod_Lojista = t.Cod_Usuario
          )
    GROUP BY t.Cod_Usuario, t.Cod_Tipo_Telefone
    HAVING COUNT(*) > 1
) t
GROUP BY t.Cod_Tipo_Telefone
ORDER BY t.Cod_Tipo_Telefone;
GO

-- ---------------------------------------------------------------------------
-- 4. Os telefones do usuario de teste (145051)
--    Confirma quais tipos ele cadastrou e quantos celulares tem.
-- ---------------------------------------------------------------------------
SELECT
    t.Cod_Telefone,
    t.Cod_Tipo_Telefone,
    t.Txt_DDD,
    t.Txt_Telefone
FROM casashopping10.dbo.BNP_USUARIOS_TELEFONES t
WHERE t.Cod_Usuario = 145051
ORDER BY t.Cod_Tipo_Telefone, t.Cod_Telefone;
GO
