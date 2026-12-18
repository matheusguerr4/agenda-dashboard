/*
 * Leitura do calendario de eventos da empresa (SPEC TBD-eventos-do-dia).
 *
 * A fonte e a tabela nomeada `CadastroEventos`, na aba "Cadastro de acoes" da
 * planilha Calendario_CasaShopping.xlsx, hospedada no OneDrive da conta de
 * servico servidor_casashopping_com. A aba "Calendario" NAO e lida: ela e
 * apresentacao (A1:CV1176, tudo formula, colunas ocultas, defined names de PDF).
 *
 * A leitura acontece no browser, com o token DELEGADO da propria pessoa, por um
 * motivo de infra: a Lambda entrou na VPC em subnets privadas sem NAT e perdeu
 * a saida para a internet (RUNBOOK-INFRA.md:114). Alcancar o Graph de la
 * exigiria NAT ou uma Lambda fora da VPC.
 *
 * O arquivo e BAIXADO e parseado aqui, em vez de lido pela API de workbook do
 * Excel. A API de workbook seria mais direta, mas a referencia de List rows
 * exige permissao delegada Files.ReadWrite — escrita em tudo que a pessoa
 * escreve, para alimentar uma tela somente leitura. Baixar o conteudo exige
 * apenas Files.Read.All. O parse vive em planilha.js e devolve exatamente o
 * mesmo formato que a Excel API devolveria, entao as regras abaixo nao sabem
 * nem se importam de onde vieram as linhas.
 *
 * Este modulo nunca escreve e nunca endereca celula por intervalo fixo
 * (RN1, RN8, RN9).
 */

// ===========================================================================
// Endereco do arquivo.
//
// driveId/itemId em vez de caminho (RN8): a pasta e mantida por uma conta de
// servico, e renomear a pasta ou mover o arquivo dentro dela nao pode derrubar
// o painel. Nao sao segredo — identificam um recurso que o token da propria
// pessoa ja pode ler.
//
// driveId confirmado em 18/12/2026: OneDrive da conta de servico
// servidor@casashopping.com — webUrl
// marcofac-my.sharepoint.com/personal/servidor_casashopping_com/Documents
// itemId confirmado no mesmo dia: Calendario_CasaShopping.xlsx em
// /Servidor/Administracao/Calendario/
// ===========================================================================
const CALENDARIO = {
  driveId: 'b!f0LdNKWoiEq1XoV-f65jL-jVdi5xu0VGpRbFYLhRHQNw_6U-nRDlSK-juLXlYHKH',
  itemId: '01HXB3A65AFKVGG5OQRFE3GPFHSYZXWAIV',
  tabela: 'CadastroEventos',
};

const GRAPH_BASE = 'https://graph.microsoft.com/v1.0';

/*
 * Guarda o conteudo entre renderizacoes da mesma sessao. A planilha muda poucas
 * vezes por semana e o arquivo tem ~390 KB: rebaixar a cada carregamento seria
 * desperdicio sem ganho.
 */
let _cacheLinhas = null;

/*
 * Ordem fixa das colunas da tabela, conforme o cabecalho na linha 8.
 * Mapear por indice e o que o Graph devolve; o nome fica documentado aqui.
 */
const COL = {
  nome: 0,
  tipo: 1,
  inicio: 2,
  fim: 3,
  horario: 4,
  local: 5,
  responsavel: 6,
  situacao: 7,
  observacoes: 8,
};

const SITUACAO_CANCELADO = 'cancelado';

// ===========================================================================
// Regras puras — sem rede, sem DOM. Testadas em eventos.test.js.
// ===========================================================================

/*
 * RN4 — o Graph devolve datas como serial do Excel, nao ISO.
 *
 * A planilha usa o sistema de datas 1900 (confirmado: workbookPr sem
 * date1904), entao a epoca e 1899-12-30. A conta inteira roda em UTC de
 * proposito: usar o construtor local de Date faria a data virar conforme o
 * fuso da maquina de quem abre o painel.
 *
 * Validado contra o dado real: 46343 -> 2026-11-17.
 */
const EPOCA_EXCEL_UTC = Date.UTC(1899, 11, 30);
const DIA_MS = 86400000;

function dataDeSerial(valor) {
  if (typeof valor !== 'number' || !Number.isFinite(valor) || valor <= 0) return null;

  const data = new Date(EPOCA_EXCEL_UTC + Math.trunc(valor) * DIA_MS);
  if (Number.isNaN(data.getTime())) return null;

  return data.toISOString().slice(0, 10);
}

/** Normaliza espacos e devolve null para vazio — nomes vem com espaco sobrando. */
function texto(valor) {
  if (valor === null || valor === undefined) return null;

  const limpo = String(valor).replace(/\s+/g, ' ').trim();
  return limpo === '' ? null : limpo;
}

/*
 * Horario e texto livre na planilha ("17h as 19h", "15h30", "12:30h"), e e
 * exibido como veio.
 *
 * Mas se alguem digitar "18:30", o Excel converte para SERIAL DE TEMPO e o
 * Graph devolve 0.770833... — sem este tratamento apareceria um decimal no
 * card.
 */
function horarioDeValor(valor) {
  if (typeof valor === 'number' && Number.isFinite(valor)) {
    const minutos = Math.round((valor % 1) * 1440);
    const hh = String(Math.floor(minutos / 60) % 24).padStart(2, '0');
    const mm = String(minutos % 60).padStart(2, '0');
    return `${hh}:${mm}`;
  }

  return texto(valor);
}

/*
 * Uma linha da tabela vira um evento, ou null quando deve ser descartada (RN5).
 *
 * Tres descartes, todos esperados em producao:
 *   1. nome vazio — a tabela tem ref A8:I106 e hoje so 38 linhas preenchidas;
 *      as 62 vazias vem no payload do Graph;
 *   2. data inconvertivel;
 *   3. fim anterior ao inicio — e o caso real de "One Elevadores"
 *      (14/12/2026 -> 04/12/2026).
 *
 * O painel nao infere nem conserta: corrigir e de quem mantem a planilha.
 */
function normalizar(values) {
  const linha = Array.isArray(values) ? values : [];
  const nome = texto(linha[COL.nome]);

  // Linha vazia nao e anomalia: nao merece aviso, so descarte.
  if (!nome) return null;

  const inicio = dataDeSerial(linha[COL.inicio]);
  const fim = dataDeSerial(linha[COL.fim]);

  if (!inicio || !fim) {
    avisar(`"${nome}" descartado: data de inicio ou fim ausente/invalida.`);
    return null;
  }

  if (fim < inicio) {
    avisar(`"${nome}" descartado: fim (${fim}) anterior ao inicio (${inicio}).`);
    return null;
  }

  return {
    nome,
    tipo: texto(linha[COL.tipo]),
    inicio,
    fim,
    horario: horarioDeValor(linha[COL.horario]),
    local: texto(linha[COL.local]),
    responsavel: texto(linha[COL.responsavel]),
    situacao: texto(linha[COL.situacao]),
    observacoes: texto(linha[COL.observacoes]),
  };
}

/*
 * RN2 — vigencia inclusiva nas duas pontas.
 *
 * As datas sao strings YYYY-MM-DD, entao a comparacao lexicografica e correta
 * por construcao e nao tem nenhuma superficie de fuso horario. Converter para
 * Date aqui so abriria espaco para erro.
 */
function vigente(evento, hoje) {
  return evento.inicio <= hoje && hoje <= evento.fim;
}

function cancelado(evento) {
  return (evento.situacao ?? '').toLowerCase() === SITUACAO_CANCELADO;
}

/*
 * C5 — distingue o que comeca hoje do que so esta em andamento.
 *
 * Importa porque a RN2 faz campanhas e obras longas aparecerem todos os dias do
 * intervalo: hoje sao 3 cards, nenhum comecando.
 */
const ORDEM_MARCADOR = ['hoje', 'comeca-hoje', 'termina-hoje', 'em-andamento'];

const ROTULO_MARCADOR = {
  'hoje': 'hoje',
  'comeca-hoje': 'começa hoje',
  'termina-hoje': 'termina hoje',
  'em-andamento': 'em andamento',
};

function marcador(evento, hoje) {
  if (evento.inicio === hoje && evento.fim === hoje) return 'hoje';
  if (evento.inicio === hoje) return 'comeca-hoje';
  if (evento.fim === hoje) return 'termina-hoje';
  return 'em-andamento';
}

/*
 * Ordem: grupo do marcador, depois alfabetica.
 *
 * NAO ordenar por Horario: e texto livre e nao e parseavel de forma confiavel
 * ("15h as 18h", "12:30h", e um "15h as 18h" grafado com til na planilha).
 */
function ordenar(eventos, hoje) {
  return [...eventos].sort((a, b) => {
    const grupo =
      ORDEM_MARCADOR.indexOf(marcador(a, hoje)) - ORDEM_MARCADOR.indexOf(marcador(b, hoje));

    return grupo !== 0 ? grupo : a.nome.localeCompare(b.nome, 'pt-BR');
  });
}

/** Vigentes hoje (RN2), sem os cancelados (C3), na ordem de exibicao (C5). */
function doDia(eventos, hoje) {
  return ordenar(
    eventos.filter((ev) => vigente(ev, hoje) && !cancelado(ev)),
    hoje
  );
}

function avisar(mensagem) {
  // Linha problematica nao pode derrubar a tela (C7) — vai para o console, que
  // e onde quem mantem a planilha consegue ver o motivo.
  if (typeof console !== 'undefined') console.warn(`[eventos] ${mensagem}`);
}

// ===========================================================================
// Camada de rede.
// ===========================================================================

/*
 * Baixa o .xlsx e devolve as linhas da tabela.
 *
 * GET /content responde 302 para um host de armazenamento que NAO aceita o
 * Authorization do Graph. Isso e seguro no browser: a especificacao do Fetch
 * manda descartar o cabecalho Authorization em redirect CROSS-ORIGIN, e
 * graph.microsoft.com -> *.sharepoint.com e cross-origin. O cabecalho nao
 * chega no destino.
 *
 * A primeira versao evitava esse redirect pedindo @microsoft.graph.downloadUrl
 * nos metadados e baixando de la. Falhou em producao em 18/12/2026: a anotacao
 * simplesmente nao veio na resposta — ela e instavel quando combinada com
 * outras propriedades no $select. Uma requisicao a menos e uma dependencia a
 * menos.
 */
async function baixarLinhas(token) {
  const resposta = await fetch(
    `${GRAPH_BASE}/drives/${CALENDARIO.driveId}/items/${CALENDARIO.itemId}/content`,
    { headers: { Authorization: `Bearer ${token}` } }
  );

  if (resposta.status === 404 || resposta.status === 410) {
    // Diagnostico especifico: o sintoma de arquivo movido e identico ao de
    // "nao ha eventos hoje".
    throw new Error(`Planilha nao encontrada (${resposta.status}).`);
  }

  if (!resposta.ok) throw new Error(`Graph respondeu ${resposta.status}`);

  const { linhas } = await lerTabela(await resposta.arrayBuffer(), CALENDARIO.tabela);
  return linhas;
}

/*
 * Carrega as linhas da planilha. Devolve null quando um redirect de
 * autenticacao esta em andamento.
 *
 * NAO recebe a data de proposito. Nada aqui depende de que dia e hoje — token,
 * download e parse sao independentes da data de referencia, e so o filtro final
 * precisa dela. Separar as duas coisas e o que permite ao chamador disparar
 * isto EM PARALELO com a chamada da API dos aniversariantes, em vez de esperar
 * ela responder para so entao comecar.
 */
async function carregarLinhas() {
  if (CALENDARIO.driveId.startsWith('<<') || CALENDARIO.itemId.startsWith('<<')) {
    throw new Error(
      'CALENDARIO.driveId/itemId nao preenchidos — ver task 1 em TASKS.md.'
    );
  }

  if (_cacheLinhas) return _cacheLinhas;

  const account = await garantirConta();
  if (!account) return null;

  const token = await obterTokenGraph(account);
  if (!token) return null;

  try {
    _cacheLinhas = await baixarLinhas(token);
  } catch (erro) {
    // 401/403 aqui e permissao, nao sessao: o token da API funcionou. Vira
    // mensagem na secao, nunca redirect de pagina (C9).
    if (/respondeu 40[13]/.test(erro.message)) throw semPermissaoDeCalendario();
    throw erro;
  }

  return _cacheLinhas;
}

/*
 * Aplica as regras do dia sobre as linhas ja carregadas.
 *
 * E aqui, e so aqui, que a data de referencia entra — preservando a RN3: o
 * "hoje" continua sendo o painel.data devolvido pela API, resolvido em
 * America/Sao_Paulo.
 */
function eventosDoDia(linhas, hoje) {
  return doDia(linhas.map(normalizar).filter(Boolean), hoje);
}

/*
 * Guard CommonJS para `node --test` rodar as regras puras sem transformar o
 * arquivo em ES module — o que obrigaria a mexer em como auth.js e index.html
 * sao carregados. Deliberadamente feio e deliberadamente barato.
 */
if (typeof module !== 'undefined') {
  module.exports = {
    COL,
    ROTULO_MARCADOR,
    dataDeSerial,
    texto,
    horarioDeValor,
    normalizar,
    vigente,
    cancelado,
    marcador,
    ordenar,
    doDia,
  };
}
