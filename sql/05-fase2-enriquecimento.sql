-- =============================================================================
-- FASE 2 — enriquecimento: cargo, loja e telefone no card
--
-- Esta e a query COMPLETA, ja validada estruturalmente. Nao esta em uso: a
-- fase 1 (sql/03-aniversariantes.sql) renderiza apenas o nome, para colocar a
-- aplicacao e a infra no ar primeiro.
--
-- Derivada da query em PRODUCAO de
--   CasaShopping/IntegracaoCRM
--   IntegracaoCRM.Infrastructure/Data/Repositories/FuncionarioLojaRepository.cs
-- que alimenta a regua de aniversario do Zoho.
--
-- PARA ATIVAR A FASE 2:
--   1. trocar a const Sql de api/Aniversariantes/AniversarianteRepository.cs
--      por esta query (sem o bloco DECLARE — os parametros vem do Dapper)
--   2. devolver os campos Cargo, Loja, Ddd, Telefone e TipoTelefoneSag em
--      AniversarianteRow
--   3. reativar o agrupamento e a precedencia de telefone em
--      AniversariantesService (versao anterior esta no historico do git)
--   4. TelefoneNormalizer e DataReferencia JA estao prontos e testados —
--      nada a fazer neles
--   5. acrescentar cargos[], lojas[] e telefone ao DTO e ao card em
--      web/index.html
--
-- O QUE MUDA EM RELACAO A FASE 1:
--   + join com BNP_CLASSIFICACOES_NIVEL2 para o NOME do cargo
--     (Cod_Classificacao_N2 = COD_CLASSIFICACAO — os dois nomes descrevem a
--     mesma chave em tabelas diferentes)
--   + loja.NOME no SELECT
--   + left join com BNP_USUARIOS_TELEFONES (Txt_DDD + Txt_Telefone)
--   - o DISTINCT sai: o grao volta a ser pessoa x cargo x loja, e o
--     agrupamento em um card por pessoa (C3, C4) passa a ser feito em C#
--
-- DIFERENCAS DELIBERADAS EM RELACAO AO IntegracaoCRM:
--   1. SEM o filtro EMAIL IS NOT NULL AND EMAIL <> ''. Aquele worker envia
--      e-mail; este painel nao usa e-mail (RN6), e exigi-lo descartaria
--      pessoas que devem aparecer.
--   2. COM filtro de dia/mes e faixa de 16 a 100 anos (RN3/RN4), que la nao
--      existem porque o worker varre a base inteira.
--   3. SEM a separacao loja/restaurante pela classificacao 790 e sem os
--      segmentos (Cod_Hierarquia = 63): o card pede apenas "loja(s)".
-- =============================================================================

DECLARE @Hoje date = CAST(GETDATE() AS date);
DECLARE @Mes1 int = MONTH(@Hoje), @Dia1 int = DAY(@Hoje);
DECLARE @Mes2 int = NULL,         @Dia2 int = NULL;

IF @Mes1 = 2 AND @Dia1 = 28 AND ISDATE(CONCAT(YEAR(@Hoje), '-02-29')) = 0
BEGIN
    SET @Mes2 = 2;
    SET @Dia2 = 29;
END

SELECT
    CAST(pessoa.COD_USUARIO AS NVARCHAR(50)) AS CodUsuario,
    pessoa.NOME                              AS Nome,
    n2.Desc_Classificacao_N2                 AS Cargo,
    loja.NOME                                AS Loja,
    tel.Txt_DDD                              AS Ddd,
    tel.Txt_Telefone                         AS Telefone,
    tel.Cod_Tipo_Telefone                    AS TipoTelefoneSag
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
  AND (
        (MONTH(pessoa.Data_nascimento) = @Mes1 AND DAY(pessoa.Data_nascimento) = @Dia1)
     OR (@Mes2 IS NOT NULL
         AND MONTH(pessoa.Data_nascimento) = @Mes2
         AND DAY(pessoa.Data_nascimento)   = @Dia2)
      )
  AND DATEDIFF(YEAR, pessoa.Data_nascimento, @Hoje) BETWEEN 16 AND 100
ORDER BY pessoa.NOME;
