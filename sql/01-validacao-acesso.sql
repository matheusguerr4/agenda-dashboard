-- =============================================================================
-- TASK 1 (bloqueante) — validar acesso de leitura do usr_cs_sag
--
-- Conectar como usr_cs_sag em rds-prd-casashopping (VPN obrigatoria).
-- Nenhum DDL, nenhum GRANT: o login ja esta mapeado em todos os bancos legados.
-- Preencher a tabela de resultado em PLAN.md secao 0.1.
-- =============================================================================

SELECT 'BNP_USUARIO'                 AS tabela, COUNT(*) AS acessivel FROM casashopping10.dbo.BNP_USUARIO                 WHERE 1 = 0
UNION ALL
SELECT 'BNP_USUARIOS_TELEFONES'      AS tabela, COUNT(*) AS acessivel FROM casashopping10.dbo.BNP_USUARIOS_TELEFONES      WHERE 1 = 0
UNION ALL
SELECT 'BNP_USUARIOS_CLASSIFICACOES' AS tabela, COUNT(*) AS acessivel FROM casashopping10.dbo.BNP_USUARIOS_CLASSIFICACOES WHERE 1 = 0
UNION ALL
SELECT 'Tb_Cad_Loja_Lojista'         AS tabela, COUNT(*) AS acessivel FROM Apl_Cad.dbo.Tb_Cad_Loja_Lojista                WHERE 1 = 0;
-- A tabela de lojas entra aqui depois que a task 2 confirmar o nome (S3).
