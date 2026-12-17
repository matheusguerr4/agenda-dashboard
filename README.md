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

## Estado

O painel lista nome, cargo(s), loja(s), telefone e as ações de Ligar/WhatsApp
de quem faz aniversário hoje, entre as pessoas de loja.

Publicado em **https://aniversarios.casashopping.com** (e no domínio do Amplify
como reserva). Acesso por conta Microsoft da organização.

| | |
|---|---|
| População | 324 pessoas com data de nascimento; 303 após o filtro de idade |
| Volume | ~0,83 aniversariante/dia — **46,7% dos dias ficam vazios** |

O estado vazio é o caso mais comum, não um erro.

### ⚠️ Antes de mexer na query

`casashopping10` é um banco legado num nível de compatibilidade antigo:
**`STRING_AGG` e `WITHIN GROUP` não funcionam**, mesmo a instância sendo SQL
Server 2019. O erro que aparece é `Incorrect syntax near '('`, não "função
desconhecida". Por isso a agregação usa `STUFF + FOR XML PATH`.

## Pendências conhecidas

- `web/auth.js` tem `<<TENANT_ID>>` e `<<CLIENT_ID>>` a preencher (bloco 2 do
  runbook).
- `logo.jpeg` na raiz não é referenciado por nada desde o commit `34c5f54`.
