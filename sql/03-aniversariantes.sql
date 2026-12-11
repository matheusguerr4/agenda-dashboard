-- =============================================================================
-- FASE 1 — pessoas de loja aniversariantes do dia, apenas o nome
--
-- Fatia vertical: o objetivo desta fase e ter a aplicacao e a infra inteira no
-- ar (auth, VPC, authorizer, Amplify). Cargo, loja e telefone entram na fase 2
-- — ver sql/05-fase2-enriquecimento.sql, que ja esta escrito.
--
-- Espelho de api/Aniversariantes/AniversarianteRepository.cs.
--
-- O FILTRO DE POPULACAO FICA, mesmo nesta fase:
--   "pessoa de loja" nao e uma tabela. Sem os 3 joins abaixo, a busca por data
--   de nascimento devolveria ~8 pessoas/dia em vez de 0,89 — consumidores, os
--   6.312 especificadores que a SPEC tirou do escopo, funcionarios do RH e as
--   proprias lojas (que no SAG tambem sao linhas de BNP_USUARIO).
--
-- O que a fase 1 dispensa em relacao a query completa:
--   * o join com BNP_CLASSIFICACOES_NIVEL2 — ele existe so para trazer o NOME
--     do cargo; o filtro da RN1 roda direto em uc.COD_CLASSIFICACAO
--   * o left join com BNP_USUARIOS_TELEFONES
--   * loja.NOME no SELECT (o join com a loja permanece: e nele que vive
--     Cod_Tipo_Unidade)
--
-- O DISTINCT substitui o agrupamento em C#: quem tem 2 cargos em 3 lojas
-- geraria 6 linhas, e nesta fase todas sao identicas.
--
-- Estrutura confirmada (ver PLAN secao 0.2):
--   Cod_Tipo_Unidade esta em casashopping10.dbo.BNP_USUARIO — no SAG a loja
--   tambem e usuario. Nao existe em Apl_Cad.
--   Vinculo: Tb_Cad_Loja_Lojista, pessoa = Cod_Lojista, loja = Cod_Loja.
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

SELECT DISTINCT
    CAST(pessoa.COD_USUARIO AS NVARCHAR(50)) AS CodUsuario,
    pessoa.NOME                              AS Nome
FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista ll

-- A pessoa de loja
INNER JOIN casashopping10.dbo.BNP_USUARIO pessoa
        ON  pessoa.COD_USUARIO = ll.Cod_Lojista
        AND pessoa.FLAG_CAD    = 1                                      -- RN1

-- RN1/RN2 — lista fechada de 8 cargos. Nunca por hierarquia: a hierarquia 51
-- mistura cargos reais com listas de mala direta.
INNER JOIN casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES uc
        ON  uc.COD_USUARIO       = ll.Cod_Lojista
        AND uc.COD_CLASSIFICACAO IN (448, 449, 450, 451, 472, 473, 474, 475)

-- A loja: tambem e linha de BNP_USUARIO, e e aqui que vive Cod_Tipo_Unidade
INNER JOIN casashopping10.dbo.BNP_USUARIO loja
        ON  loja.COD_USUARIO      = ll.Cod_Loja
        AND loja.FLAG_CAD         = 1
        AND loja.Cod_Tipo_Unidade = 2                                   -- RN1

WHERE pessoa.Data_nascimento IS NOT NULL
  AND (
        (MONTH(pessoa.Data_nascimento) = @Mes1 AND DAY(pessoa.Data_nascimento) = @Dia1)
     OR (@Mes2 IS NOT NULL
         AND MONTH(pessoa.Data_nascimento) = @Mes2
         AND DAY(pessoa.Data_nascimento)   = @Dia2)                     -- RN4
      )
  AND DATEDIFF(YEAR, pessoa.Data_nascimento, @Hoje) BETWEEN 16 AND 100  -- RN3
ORDER BY pessoa.NOME;
