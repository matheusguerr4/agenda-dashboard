/*
 * Autenticacao via Microsoft Entra ID (RN7).
 *
 * MSAL.js com authorization code + PKCE, app single-tenant. O token obtido aqui
 * e enviado como Bearer para o API Gateway, que o valida no JWT authorizer
 * nativo. Nenhum codigo de validacao de token existe neste projeto.
 *
 * Pela RN8 nao ha verificacao de App Role, grupo ou claim "roles": qualquer
 * conta autenticada da organizacao ve todo o conteudo do painel. Decisao de
 * negocio registrada na SPEC.
 */

// ===========================================================================
// App registration do tenant CasaShopping (casashopping.com).
// Nenhum destes valores e segredo: num SPA (public client) eles sao publicos
// por definicao — o que protege a API e o JWT authorizer, nao o sigilo do ID.
// ===========================================================================
const CONFIG = {
  tenantId: 'd9b2acbe-b3fd-4734-bd26-2e99e5e70eb8',
  clientId: 'f91d8767-9a57-4471-8618-fa5baad32d87',
  apiBase: 'https://5gq7bwjd52.execute-api.us-east-2.amazonaws.com',
};

/*
 * O escopo PRECISA ser o escopo exposto pela propria app registration.
 * Pedir "User.Read" ou qualquer escopo de Graph devolve um token cuja audiencia
 * e o Microsoft Graph — o authorizer rejeita, e a mensagem de erro nao explica
 * o motivo. E o segundo erro mais comum deste setup, depois do
 * requestedAccessTokenVersion.
 */
const SCOPES = [`api://${CONFIG.clientId}/acesso`];

/*
 * Escopo DELEGADO do Graph para ler a planilha do calendario (RN6).
 *
 * Delegado, nao de aplicacao: a leitura usa o token da propria pessoa, e quem
 * autoriza sao os grupos de permissao da pasta no OneDrive. Nao existe client
 * secret neste fluxo — a pendencia de apagar o secret do ContatosADM segue
 * valida e independente.
 *
 * Files.Read.All e mais amplo que a pasta (permite ler tudo que a pessoa ja
 * pode ler), e e o menor escopo disponivel para um OneDrive pessoal de
 * terceiro: Sites.Selected nao se aplica a drive pessoal.
 *
 * ATENCAO — escopo NAO confirmado. A referencia da operacao List rows exige
 * Files.ReadWrite como minimo delegado; a visao geral do Excel diz que
 * Files.Read basta. A task 1 de TBD-eventos-do-dia decide por teste. Se exigir
 * escrita, a contingencia e a task 9: baixar o .xlsx por /content, que aceita
 * Files.Read.All, e parsear no browser.
 */
const GRAPH_SCOPES = ['https://graph.microsoft.com/Files.Read.All'];

/*
 * Instancia preguicosa, nao no topo do arquivo.
 *
 * Construir no topo faz qualquer falha de carregamento do MSAL virar
 * "Cannot access 'msalApp' before initialization" — um erro de zona morta
 * temporal que nao diz nada sobre a causa real. Adiando a construcao, a
 * mensagem aponta o problema de verdade.
 */
let _msalApp = null;

function obterMsalApp() {
  if (_msalApp) return _msalApp;

  if (typeof msal === 'undefined') {
    throw new Error(
      'A biblioteca MSAL nao carregou. Verifique o <script> do CDN em index.html.'
    );
  }

  _msalApp = new msal.PublicClientApplication({
    auth: {
      clientId: CONFIG.clientId,
      authority: `https://login.microsoftonline.com/${CONFIG.tenantId}`,
      redirectUri: window.location.origin + window.location.pathname,
    },
    cache: {
      cacheLocation: 'sessionStorage',
      storeAuthStateInCookie: false,
    },
  });

  return _msalApp;
}

/** Resolve a conta ativa, disparando o login redirect quando nao houver (C9). */
async function garantirConta() {
  const msalApp = obterMsalApp();
  await msalApp.initialize();

  const resposta = await msalApp.handleRedirectPromise();
  if (resposta?.account) {
    msalApp.setActiveAccount(resposta.account);
    return resposta.account;
  }

  const contas = msalApp.getAllAccounts();
  if (contas.length > 0) {
    msalApp.setActiveAccount(contas[0]);
    return contas[0];
  }

  /*
   * Sem conta: redireciona para o login sem expor nenhum dado (C9).
   *
   * APENAS o escopo da API. Incluir o do Graph aqui parece uma otimizacao
   * (consentir tudo de uma vez), mas e uma armadilha: Files.Read.All exige
   * consentimento de ADMINISTRADOR, e um escopo assim no login faz o AAD
   * responder "Need admin approval" e BLOQUEAR a entrada — derrubando ate os
   * aniversariantes, que nao tem nada com o Graph.
   *
   * E desnecessario de todo jeito: com o consentimento de admin concedido no
   * tenant, acquireTokenSilent do Graph funciona sem nenhuma interacao.
   */
  await msalApp.loginRedirect({ scopes: SCOPES });
  return null;
}

async function obterToken(account) {
  const msalApp = obterMsalApp();
  try {
    const { accessToken } = await msalApp.acquireTokenSilent({ scopes: SCOPES, account });
    return accessToken;
  } catch (erro) {
    if (erro instanceof msal.InteractionRequiredAuthError) {
      await msalApp.acquireTokenRedirect({ scopes: SCOPES, account });
      return null;
    }
    throw erro;
  }
}

/*
 * Token de audiencia Microsoft Graph.
 *
 * Espelha obterToken, mas e um token DIFERENTE: mesma conta, outro recurso.
 * Nao da para reaproveitar o token da API — a audiencia nao bate e o Graph
 * devolveria 401 sem explicar o motivo.
 */
async function obterTokenGraph(account) {
  const msalApp = obterMsalApp();
  try {
    const { accessToken } = await msalApp.acquireTokenSilent({ scopes: GRAPH_SCOPES, account });
    return accessToken;
  } catch (erro) {
    if (erro instanceof msal.InteractionRequiredAuthError) {
      /*
       * NUNCA redireciona aqui.
       *
       * O token do Graph e secundario: o login ja aconteceu para a API. Se o
       * silencioso falha, falta CONSENTIMENTO — e redirecionar nao resolve
       * consentimento de admin, so navega a pagina inteira para fora e volta
       * sem token, em loop. Pela C9 a falha dos eventos nao pode levar os
       * aniversariantes junto, e um redirect de pagina leva.
       */
      throw semPermissaoDeCalendario();
    }
    throw erro;
  }
}

/** Erro reconhecivel pela secao de eventos, para render uma mensagem propria. */
function semPermissaoDeCalendario() {
  const erro = new Error(
    'Sem permissao para ler o calendario: Files.Read.All ainda nao foi concedido.'
  );
  erro.semPermissao = true;
  return erro;
}

/*
 * Primeiro nome de quem esta logado, para a saudacao. Null quando a conta ainda
 * nao resolveu ou nao tem displayName — nesse caso a saudacao fica so "Ola".
 *
 * Alguns tenants gravam o displayName como "SOBRENOME, Nome": por isso o trecho
 * depois da virgula tem precedencia, senao a saudacao viraria "Ola, SOBRENOME,".
 */
function primeiroNome() {
  const nome = _msalApp?.getActiveAccount?.()?.name?.trim();
  if (!nome) return null;

  const base = nome.includes(',') ? nome.split(',').pop() : nome;
  return base.trim().split(/\s+/)[0] || null;
}

/** GET autenticado no painel. Devolve o PainelDto da API. */
async function buscarAniversariantes() {
  const account = await garantirConta();
  if (!account) return null; // redirect em andamento

  const token = await obterToken(account);
  if (!token) return null; // redirect em andamento

  const resposta = await fetch(`${CONFIG.apiBase}/aniversariantes`, {
    headers: { Authorization: `Bearer ${token}` },
  });

  if (resposta.status === 401 || resposta.status === 403) {
    // Token expirado ou rejeitado pelo authorizer: refaz o fluxo interativo.
    await obterMsalApp().acquireTokenRedirect({ scopes: SCOPES, account });
    return null;
  }

  if (!resposta.ok) {
    throw new Error(`API respondeu ${resposta.status}`);
  }

  return resposta.json();
}
