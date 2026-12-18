# Painel do Dia — Eventos e Aniversariantes

Painel interno de leitura que mostra, para o dia corrente, os **eventos
vigentes** da empresa e as **pessoas de loja** que fazem aniversário.

Especificação, plano técnico e tasks:

| Demanda | Pasta |
|---|---|
| Painel de aniversariantes (fechada) | `casaagenda/.claude/tasks/TBD-painel-aniversariantes/` |
| Eventos do dia | `casaagenda/.claude/tasks/TBD-eventos-do-dia/` |

## Estrutura

```
api/              Lambda .NET 8 (recurso AWS: GraphProxy, assembly: AgendaApi)
api.tests/        testes das regras puras (RN4 fuso/29-02, RN5 telefone)
sql/              scripts de validação e a query do painel
web/              frontend estático publicado no Amplify
  auth.js           MSAL — token da API e token do Graph
  planilha.js       leitor de .xlsx (zip + XML), sem biblioteca
  planilha.test.js  testes do leitor, inclusive contra a planilha real
  eventos.js        download da planilha + regras de evento
  eventos.test.js   testes das regras de evento (node --test)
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

Os **eventos** não passam por esse caminho. O browser lê a planilha direto do
Graph, com o token **delegado** da própria pessoa:

```
Browser (MSAL.js)
   ↓ access token de audiência Graph, escopo delegado Files.Read.All
graph.microsoft.com
   GET /drives/{driveId}/items/{itemId}/content
   ↓ 302 para o host de armazenamento (o browser descarta o Authorization,
     porque o redirect é cross-origin)
.xlsx → planilha.js → linhas da tabela CadastroEventos
```

> Uma versão anterior pedia `@microsoft.graph.downloadUrl` nos metadados para
> evitar o redirect. **Falhou em produção em 18/12/2026**: a anotação não veio
> na resposta — ela é instável quando combinada com outras propriedades no
> `$select`. O `/content` direto não tem essa dependência.

Não se usa a **API de workbook do Excel**, que seria mais direta: a referência de
[List rows](https://learn.microsoft.com/en-us/graph/api/table-list-rows?view=graph-rest-1.0)
exige permissão delegada `Files.ReadWrite` — escrita em tudo que a pessoa
escreve, para alimentar uma tela somente leitura. O download exige só
`Files.Read.All`. Ela também declara `Application: Not supported`, então
app-only nunca foi opção.

A leitura é no browser porque a Lambda está em subnets privadas sem NAT e
**não tem saída para a internet** — ver `RUNBOOK-INFRA.md`. Não há credencial de
Graph na AWS, nem client secret neste fluxo.

Nenhum código de autenticação existe neste repositório: quem valida o token é o
JWT authorizer do API Gateway. Pela RN8 não há verificação de role ou grupo —
qualquer conta autenticada da organização vê o painel.

## Rodar os testes

```bash
dotnet test api.tests/AgendaApi.Tests.csproj   # 30 testes — backend
node --test 'web/*.test.js'                    # 34 testes — evento e planilha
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

Acima dela, a seção **Eventos de hoje** lista as ações vigentes do calendário da
empresa (`Início ≤ hoje ≤ Fim`), sem as canceladas, cada uma marcada como
*começa hoje*, *termina hoje* ou *em andamento*. As duas seções carregam de
forma independente: uma falhar não apaga a outra.

As duas são `<details>` nativos — abrem e fecham no clique, funcionam por
teclado e a escolha fica no `localStorage`. O cabeçalho saúda pelo primeiro
nome da conta logada, com `Olá` sozinho quando o `displayName` não vem.

Publicado em **https://aniversarios.casashopping.com** (e no domínio do Amplify
como reserva). Acesso por conta Microsoft da organização.

| | |
|---|---|
| População | 324 pessoas com data de nascimento; 303 após o filtro de idade |
| Volume | ~0,83 aniversariante/dia — **46,7% dos dias ficam vazios** |

O estado vazio é o caso mais comum, não um erro.

### ⚠️ Antes de mexer no leitor de planilha

Os testes de ponta a ponta de `planilha.test.js` leem a **planilha real** pela
cópia sincronizada do OneDrive, e são **pulados** quando o arquivo não existe —
não falham. O arquivo não entra no repositório porque ele é público e a planilha
tem dados de eventos da empresa. Para apontar outro caminho:

```bash
CALENDARIO_XLSX=/caminho/arquivo.xlsx node --test 'web/*.test.js'
```

O leitor lê os tamanhos de nome e extra do **cabeçalho local** de cada entrada
do zip, não os do diretório central: eles podem diferir, e reaproveitar os do
diretório é o erro que mais quebra leitor de zip escrito à mão.

## ⚠️ Antes de mexer na query

`casashopping10` é um banco legado num nível de compatibilidade antigo:
**`STRING_AGG` e `WITHIN GROUP` não funcionam**, mesmo a instância sendo SQL
Server 2019. O erro que aparece é `Incorrect syntax near '('`, não "função
desconhecida". Por isso a agregação usa `STUFF + FOR XML PATH`.

## Pendências conhecidas

- **`web/eventos.js` tem `<<DRIVE_ID>>` e `<<ITEM_ID>>` a preencher.** Saem da
  task 1 de `TBD-eventos-do-dia` (`GET /me/drive/sharedWithMe`). Sem eles a
  seção de eventos lança erro explícito em vez de chamar o Graph com um
  endereço inválido.
- **`Files.Read.All` delegado ainda precisa de consentimento de administrador**
  no app registration `ContatosADM` — task 3 de `TBD-eventos-do-dia`.
- `logo.jpeg` na raiz não é referenciado por nada desde o commit `34c5f54`.
