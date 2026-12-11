-- =============================================================================
-- ESPECIFICADORES DO CASAPREMIUM — FORA DO ESCOPO
--
-- ⚠️ RECONSTRUCAO, NAO O ORIGINAL.
--
-- A SPEC afirma que "a query validada para essa populacao fica preservada em
-- especificadores-fora-de-escopo.sql". O arquivo nao existia no repositorio —
-- a query original, com os numeros validados em producao (~6.312 pessoas,
-- ~17/dia), nao foi recuperada.
--
-- O que esta abaixo foi reconstruido a partir de duas fontes:
--   1. os criterios citados na propria SPEC (TIPO_USUARIO = 4 + COD_AREA = 3)
--   2. o padrao de consulta em producao do CasaWork
--      (cw-backend/CasaWork/Features/ProfissionaisCp/ProfissionalCpRepository.cs)
--      e do sso-service (sso-api/Infrastructure/Sag/SagRepository.cs)
--
-- NAO foi executada nem validada. Se os especificadores voltarem ao escopo,
-- tratar isto como ponto de partida e revalidar as contagens, nao como
-- resultado confiavel.
--
-- Retirado do escopo por decisao de negocio. Ver SPEC, secao "Fora do escopo".
-- =============================================================================

DECLARE @Hoje date = CAST(GETDATE() AS date);

SELECT
    CAST(P.COD_USUARIO AS NVARCHAR(50)) AS CodUsuario,
    P.Nome                              AS Nome,
    P.Data_nascimento                   AS DataNascimento
FROM casashopping10.dbo.BNP_USUARIO P
JOIN casashopping10.dbo.BNP_AREA_USUARIO AU
       ON AU.COD_USUARIO = P.COD_USUARIO
      AND AU.COD_AREA = 3              -- CasaPremium
      AND AU.FLAG_APROVADO = 1         -- fonte canonica de "e especificador" (doc do SSO)
WHERE P.TIPO_USUARIO = 4
  AND P.FLAG_CAD = 1
  AND P.Data_nascimento IS NOT NULL
  AND MONTH(P.Data_nascimento) = MONTH(@Hoje)
  AND DAY(P.Data_nascimento)   = DAY(@Hoje)
  AND DATEDIFF(YEAR, P.Data_nascimento, @Hoje) BETWEEN 16 AND 100
ORDER BY P.Nome;

-- Evidencia de dado sujo medida nesta populacao e registrada na SPEC (RN3):
--   647 registros nos buckets 1900 e 1910, zero nascidos nos anos 1920
--   11 registros em 1900-01-01
--   datas futuras ate 2056-08-27
