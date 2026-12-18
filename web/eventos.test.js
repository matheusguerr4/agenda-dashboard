/*
 * Regras puras da leitura do calendario (SPEC TBD-eventos-do-dia).
 *
 *   node --test web/eventos.test.js
 *
 * Testa so o que e puro: conversao de data, descarte de linha, vigencia,
 * marcador e ordenacao. A camada de rede nao entra aqui — precisaria de MSAL e
 * de um token real, e o que ela tem de logica proprio e tratamento de status.
 *
 * As linhas usadas nos casos sao as REAIS da planilha, incluindo as com
 * defeito: so assim o teste prova o comportamento em producao.
 */
const test = require('node:test');
const assert = require('node:assert/strict');

const {
  dataDeSerial,
  texto,
  horarioDeValor,
  normalizar,
  vigente,
  cancelado,
  marcador,
  ordenar,
  doDia,
} = require('./eventos.js');

// Linha da tabela na ordem do cabecalho (linha 8 da aba "Cadastro de acoes").
const linha = (nome, tipo, inicio, fim, horario, local, resp, situacao, obs) =>
  [nome, tipo, inicio, fim, horario ?? '', local ?? '', resp ?? '', situacao ?? '', obs ?? ''];

// ---------------------------------------------------------------------------
// RN4 — serial do Excel
// ---------------------------------------------------------------------------

test('RN4 — converte o serial do Excel usando a epoca 1899-12-30', () => {
  // Ancora validada contra o dado real da planilha.
  assert.equal(dataDeSerial(46343), '2026-11-17'); // Mostra Morar Mais (inicio)
  assert.equal(dataDeSerial(46374), '2026-12-18'); // 18/12/2026
  assert.equal(dataDeSerial(46023), '2026-01-01');
});

test('RN4 — serial fracionario cai no dia, sem arrastar a hora', () => {
  assert.equal(dataDeSerial(46374.9999), '2026-12-18');
});

test('RN4 — o resultado nao depende do fuso da maquina', () => {
  // A conta roda em UTC; um Date local de 2026-11-17 em UTC-3 seria 11-16T03:00Z
  // e a fatia ISO devolveria o dia errado. Este teste trava isso.
  assert.equal(dataDeSerial(46343).slice(0, 10), '2026-11-17');
});

test('RN5 — valor que nao e numero finito positivo vira null', () => {
  for (const invalido of [null, undefined, '', 'amanha', '46343', 0, -1, NaN, Infinity, {}]) {
    assert.equal(dataDeSerial(invalido), null, `falhou para ${JSON.stringify(invalido)}`);
  }
});

// ---------------------------------------------------------------------------
// Normalizacao de texto
// ---------------------------------------------------------------------------

test('texto — apara sobra de espaco, que existe no dado real', () => {
  // "Inauguracao Triad Blindados " e "Journeys " vem com espaco no fim.
  assert.equal(texto('Inauguração Triad Blindados '), 'Inauguração Triad Blindados');
  assert.equal(texto('Dame  &  Ferrara'), 'Dame & Ferrara');
});

test('texto — vazio e ausente viram null, para o card omitir o campo (C8)', () => {
  for (const vazio of ['', '   ', null, undefined]) assert.equal(texto(vazio), null);
});

// ---------------------------------------------------------------------------
// Risco 5 — Horario virando numero
// ---------------------------------------------------------------------------

test('Horario — texto livre passa intacto', () => {
  assert.equal(horarioDeValor('10h30 às 16h'), '10h30 às 16h');
  assert.equal(horarioDeValor('12:30h'), '12:30h');
  assert.equal(horarioDeValor('15h ãs 18h'), '15h ãs 18h'); // erro de grafia preservado
});

test('Horario — serial de tempo do Excel vira HH:mm em vez de decimal', () => {
  // Quem digitar "18:30" faz o Excel gravar 0.770833..., e sem tratamento
  // apareceria o decimal no card.
  assert.equal(horarioDeValor(18.5 / 24), '18:30');
  assert.equal(horarioDeValor(9 / 24), '09:00');
  assert.equal(horarioDeValor(0), '00:00');
});

test('Horario — vazio vira null', () => {
  assert.equal(horarioDeValor(''), null);
});

// ---------------------------------------------------------------------------
// RN5 — descarte de linha
// ---------------------------------------------------------------------------

test('RN5 — linha vazia da tabela e descartada sem alarde', () => {
  // A tabela tem ref A8:I106 e hoje so 38 linhas preenchidas: as 62 vazias
  // chegam no payload do Graph.
  assert.equal(normalizar(['', '', '', '', '', '', '', '', '']), null);
  assert.equal(normalizar([]), null);
  assert.equal(normalizar(undefined), null);
});

test('RN5 — linha sem data de inicio ou fim e descartada', () => {
  assert.equal(normalizar(linha('Sem datas', 'Evento', '', '')), null);
  assert.equal(normalizar(linha('So inicio', 'Evento', 46374, '')), null);
});

test('RN5 — data invertida e descartada (caso real: One Elevadores)', () => {
  // Inicio 14/12/2026, fim 04/12/2026. Pela RN2 nunca apareceria em dia nenhum;
  // o descarte explicito deixa o motivo no console em vez de sumir calado.
  assert.equal(
    normalizar(linha('One Elevadores ', 'Evento de loja', 46370, 46360, '8h às 16h')),
    null
  );
});

test('normalizar — linha valida vira evento com todos os campos', () => {
  const evento = normalizar(
    linha(
      'Brunch Novos Talentos',
      'Evento',
      46343,
      46343,
      '10h30 às 16h',
      'Espaço Casa',
      'Marketing',
      'Confirmado'
    )
  );

  assert.deepEqual(evento, {
    nome: 'Brunch Novos Talentos',
    tipo: 'Evento',
    inicio: '2026-11-17',
    fim: '2026-11-17',
    horario: '10h30 às 16h',
    local: 'Espaço Casa',
    responsavel: 'Marketing',
    situacao: 'Confirmado',
    observacoes: null,
  });
});

// ---------------------------------------------------------------------------
// RN2 — vigencia
// ---------------------------------------------------------------------------

const campanha = { nome: 'Compre e Ganhe Natal', inicio: '2026-11-17', fim: '2026-12-23' };

test('RN2 — vigencia e inclusiva nas duas pontas', () => {
  assert.equal(vigente(campanha, '2026-11-17'), true, 'primeiro dia');
  assert.equal(vigente(campanha, '2026-12-23'), true, 'ultimo dia');
  assert.equal(vigente(campanha, '2026-12-18'), true, 'meio');
  assert.equal(vigente(campanha, '2026-11-16'), false, 'vespera');
  assert.equal(vigente(campanha, '2026-12-24'), false, 'dia seguinte');
});

test('RN2 — evento de um dia so e vigente nesse dia', () => {
  const umDia = { nome: 'Talk', inicio: '2026-12-18', fim: '2026-12-18' };

  assert.equal(vigente(umDia, '2026-12-18'), true);
  assert.equal(vigente(umDia, '2026-12-17'), false);
  assert.equal(vigente(umDia, '2026-12-19'), false);
});

// ---------------------------------------------------------------------------
// C3 — cancelado
// ---------------------------------------------------------------------------

test('C3 — cancelado e reconhecido independente de caixa', () => {
  assert.equal(cancelado({ situacao: 'Cancelado' }), true);
  assert.equal(cancelado({ situacao: 'CANCELADO' }), true);
  assert.equal(cancelado({ situacao: 'Confirmado' }), false);
  assert.equal(cancelado({ situacao: 'a confirmar' }), false);
  assert.equal(cancelado({ situacao: null }), false);
});

// ---------------------------------------------------------------------------
// C5 — marcador
// ---------------------------------------------------------------------------

test('C5 — os quatro marcadores', () => {
  const hoje = '2026-12-18';

  assert.equal(marcador({ inicio: hoje, fim: hoje }, hoje), 'hoje');
  assert.equal(marcador({ inicio: hoje, fim: '2026-12-23' }, hoje), 'comeca-hoje');
  assert.equal(marcador({ inicio: '2026-11-17', fim: hoje }, hoje), 'termina-hoje');
  assert.equal(marcador({ inicio: '2026-11-17', fim: '2027-01-17' }, hoje), 'em-andamento');
});

test('C5 — ordem e por grupo do marcador, depois alfabetica em pt-BR', () => {
  const hoje = '2026-12-18';

  const eventos = [
    { nome: 'Zeta em andamento', inicio: '2026-11-17', fim: '2027-01-17' },
    { nome: 'Ótima que começa', inicio: hoje, fim: '2026-12-23' },
    { nome: 'Alfa em andamento', inicio: '2026-11-17', fim: '2027-01-17' },
    { nome: 'Beta so hoje', inicio: hoje, fim: hoje },
    { nome: 'Gama que termina', inicio: '2026-11-17', fim: hoje },
    { nome: 'Abacate que começa', inicio: hoje, fim: '2026-12-23' },
  ];

  assert.deepEqual(
    ordenar(eventos, hoje).map((e) => e.nome),
    [
      'Beta so hoje',
      'Abacate que começa',
      'Ótima que começa', // acento ordenado por pt-BR, nao por code point
      'Gama que termina',
      'Alfa em andamento',
      'Zeta em andamento',
    ]
  );
});

test('ordenar — nao muta o array recebido', () => {
  const eventos = [
    { nome: 'B', inicio: '2026-12-18', fim: '2026-12-18' },
    { nome: 'A', inicio: '2026-12-18', fim: '2026-12-18' },
  ];

  ordenar(eventos, '2026-12-18');
  assert.equal(eventos[0].nome, 'B');
});

// ---------------------------------------------------------------------------
// doDia — o cenario real de 18/12/2026
// ---------------------------------------------------------------------------

test('doDia — reproduz o estado real da planilha em 18/12/2026', () => {
  const hoje = '2026-12-18';

  const planilha = [
    linha('Mostra Morar Mais', 'Evento', 46343, 46404, '', 'Ex-Evviva', 'Marketing', 'Confirmado'),
    linha('Compre e Ganhe Natal', 'Campanha', 46343, 46379, '', '', 'Marketing', 'Confirmado'),
    linha('Revitalização Espaço Casa', 'Revitalização', 46371, 46431, '', 'Bloco O/P', 'Obras', 'Confirmado'),
    linha('Festa de Confraternização', 'Evento', 46377, 46377, '18h30', 'Aventura Lab', 'Administração', 'Confirmado'),
    linha('One Elevadores ', 'Evento de loja', 46370, 46360, '8h às 16h', 'Espaço Casa', 'Lojista', 'Confirmado'),
    ['', '', '', '', '', '', '', '', ''],
  ];

  const eventos = doDia(planilha.map(normalizar).filter(Boolean), hoje);

  // Tres vigentes, todos em andamento, nenhum comecando — e o caso mais comum.
  assert.deepEqual(
    eventos.map((e) => e.nome),
    ['Compre e Ganhe Natal', 'Mostra Morar Mais', 'Revitalização Espaço Casa']
  );
  assert.ok(eventos.every((e) => marcador(e, hoje) === 'em-andamento'));
});

test('C3 — cancelado some mesmo estando vigente', () => {
  const hoje = '2026-12-18';

  const eventos = doDia(
    [
      linha('Campanha viva', 'Campanha', 46343, 46379, '', '', 'Marketing', 'Confirmado'),
      linha('Campanha morta', 'Campanha', 46343, 46379, '', '', 'Marketing', 'Cancelado'),
    ]
      .map(normalizar)
      .filter(Boolean),
    hoje
  );

  assert.deepEqual(eventos.map((e) => e.nome), ['Campanha viva']);
});

test('C4 — "a confirmar" permanece visivel', () => {
  const eventos = doDia(
    [linha('Save the date', 'Evento CasaPremium', 46374, 46374, '', '', '', 'a confirmar')]
      .map(normalizar)
      .filter(Boolean),
    '2026-12-18'
  );

  assert.equal(eventos.length, 1);
  assert.equal(eventos[0].situacao, 'a confirmar');
});

test('C6 — dia sem acao vigente devolve lista vazia, nao erro', () => {
  const eventos = doDia(
    [linha('Feira de Milão 2027', 'Evento', 46490, 46495, '', 'Milão', 'CasaPremium', 'Confirmado')]
      .map(normalizar)
      .filter(Boolean),
    '2026-12-18'
  );

  assert.deepEqual(eventos, []);
});
