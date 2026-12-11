# Painel de Aniversariantes — Pessoas de Loja

Painel interno de leitura que mostra as **pessoas de loja** do Casa Shopping que
fazem aniversário no dia, para contato de relacionamento.

Especificação, plano técnico e tasks:
`casaagenda/.claude/tasks/TBD-painel-aniversariantes/`.

## Estrutura

```
api/              Lambda .NET 8 (recurso AWS: GraphProxy, assembly: AgendaApi)
api.tests/        testes das regras puras (RN4 fuso/29-02, RN5 telefone)
sql/              scripts de validação e a query do painel
web/              frontend estático publicado no Amplify
amplify.yml       aponta o build do Amplify para web/
```

## Arquitetura

```
Browser (Amplify + MSAL.js)
   ↓ authorization code + PKCE
login.microsoftonline.com          app single-tenant
   ↓ access token
API Gateway HTTP API 5gq7bwjd52    JWT authorizer → Entra
   ↓
Lambda GraphProxy (dotnet8, na VPC)
   ↓ 1433
RDS SQL Server (privado) — casashopping10 + Apl_Cad
```

Nenhum código de autenticação existe neste repositório: quem valida o token é o
JWT authorizer do API Gateway. Pela RN8 não há verificação de role ou grupo —
qualquer conta autenticada da organização vê o painel.

## Rodar os testes

```bash
dotnet test api.tests/AgendaApi.Tests.csproj
```

## Deploy

| Parte | Como |
|---|---|
| Lambda | `dotnet lambda deploy-function` em `api/` (defaults em `aws-lambda-tools-defaults.json`) |
| Frontend | push na branch `main` → build automático do Amplify `d3j4cwq3h6hf5q` |

Passo a passo de infra (SG, VPC, authorizer, Entra):
`../.claude/tasks/TBD-painel-aniversariantes/RUNBOOK-INFRA.md`

## Fases

**Fase 1 (atual) — o painel lista os nomes de quem faz aniversário hoje.**
O objetivo é ter a aplicação e a infra inteira no ar: login pelo Entra, Lambda
dentro da VPC, authorizer no API Gateway, Amplify publicando. A query já aplica
o filtro de população da RN1 — sem ele a busca por data de nascimento
devolveria ~8 pessoas/dia em vez de 0,89, incluindo consumidores e os 6.312
especificadores que a SPEC tirou do escopo.

**Fase 2 — cargo, loja, telefone e as ações de Ligar/WhatsApp no card.**
Já está preparada: a query completa está em `sql/05-fase2-enriquecimento.sql`
com o passo a passo de ativação no cabeçalho, e `TelefoneNormalizer` (RN5) e
`DataReferencia` (RN4) estão implementados e cobertos por testes.

## Pendências conhecidas

- `web/auth.js` tem `<<TENANT_ID>>` e `<<CLIENT_ID>>` a preencher (bloco 2 do
  runbook).
- `logo.jpeg` na raiz não é referenciado por nada desde o commit `34c5f54`.
