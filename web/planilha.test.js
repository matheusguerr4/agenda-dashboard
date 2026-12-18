/*
 * Leitor de .xlsx (SPEC TBD-eventos-do-dia, task 9).
 *
 *   node --test web/planilha.test.js
 *
 * Os testes de ponta a ponta rodam contra a PLANILHA REAL, pela copia
 * sincronizada do OneDrive. O arquivo NAO entra no repositorio: ele tem dados de
 * eventos da empresa e este repositorio e publico. Sem o arquivo, so os testes
 * de ponta a ponta sao pulados; os de unidade rodam sempre.
 *
 * Para apontar para outro caminho:
 *   CALENDARIO_XLSX=/caminho/para/arquivo.xlsx node --test web/planilha.test.js
 */
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');

const {
  lerTabela,
  lerIntervalo,
  indiceDeColuna,
  decodificar,
  lerStringsCompartilhadas,
} = require('./planilha.js');

const { normalizar, doDia, marcador } = require('./eventos.js');

const CAMINHO =
  process.env.CALENDARIO_XLSX ??
  path.join(
    os.homedir(),
    'Library/CloudStorage/OneDrive-CasaShopping/Servidor/Administração/Calendario/Calendario_CasaShopping.xlsx'
  );

const temArquivo = fs.existsSync(CAMINHO);
const comArquivo = { skip: temArquivo ? false : `planilha nao encontrada em ${CAMINHO}` };

// ---------------------------------------------------------------------------
// Unidade
// ---------------------------------------------------------------------------

test('indiceDeColuna — converte letras de coluna', () => {
  assert.equal(indiceDeColuna('A'), 0);
  assert.equal(indiceDeColuna('I'), 8);
  assert.equal(indiceDeColuna('Z'), 25);
  assert.equal(indiceDeColuna('AA'), 26);
  assert.equal(indiceDeColuna('CV'), 99); // ultima coluna da aba Calendario
});

test('lerIntervalo — decompoe o ref da tabela', () => {
  assert.deepEqual(lerIntervalo('A8:I106'), {
    colunaInicial: 0,
    colunaFinal: 8,
    linhaInicial: 8,
    linhaFinal: 106,
  });
});

test('decodificar — resolve as entidades que o Excel grava', () => {
  // Nome de loja com & vira &amp; no XML: sem isto o card mostraria "Dame &amp; Ferrara".
  assert.equal(decodificar('Dame &amp; Ferrara'), 'Dame & Ferrara');
  assert.equal(decodificar('&lt;tag&gt;'), '<tag>');
  assert.equal(decodificar('aspas &quot;x&quot; e &apos;y&apos;'), 'aspas "x" e \'y\'');
  assert.equal(decodificar('&#231;&#227;o'), 'ção');
  assert.equal(decodificar('&#xe7;&#xe3;o'), 'ção');
  assert.equal(decodificar('sem entidade'), 'sem entidade');
});

test('lerStringsCompartilhadas — junta os <t> de um mesmo <si>', () => {
  // Texto com formatacao mista chega quebrado em varios <t> dentro do mesmo <si>.
  const xml =
    '<sst><si><t>Simples</t></si>' +
    '<si><r><t>Par</t></r><r><t>tido</t></r></si>' +
    '<si><t xml:space="preserve">Espa&#231;o </t></si></sst>';

  assert.deepEqual(lerStringsCompartilhadas(xml), ['Simples', 'Partido', 'Espaço ']);
});

// ---------------------------------------------------------------------------
// Ponta a ponta contra a planilha real
// ---------------------------------------------------------------------------

const lerPlanilha = () => lerTabela(fs.readFileSync(CAMINHO), 'CadastroEventos');

test('lê as 9 colunas da tabela CadastroEventos, com acento', comArquivo, async () => {
  const { colunas } = await lerPlanilha();

  assert.deepEqual(colunas, [
    'Nome do evento',
    'Tipo da ação',
    'Início',
    'Fim',
    'Horário',
    'Local',
    'Responsável geral',
    'Situação',
    'Observações',
  ]);
});

test('devolve as linhas de dados sem o cabeçalho', comArquivo, async () => {
  const { linhas } = await lerPlanilha();

  // ref A8:I106 — cabecalho na 8, dados da 9 a 106.
  assert.equal(linhas.length, 98);
  assert.ok(linhas.every((l) => l.length === 9));
});

test('datas chegam como serial do Excel, igual à Excel API', comArquivo, async () => {
  const { linhas } = await lerPlanilha();
  const morarMais = linhas.find((l) => l[0] === 'Mostra Morar Mais');

  assert.ok(morarMais, 'linha de referência sumiu da planilha');
  assert.equal(typeof morarMais[2], 'number');
  assert.equal(morarMais[2], 46343); // 17/11/2026 — ancora da RN4
});

test('célula vazia vira string vazia, não undefined', comArquivo, async () => {
  const { linhas } = await lerPlanilha();
  const vazias = linhas.filter((l) => l[0] === '');

  assert.ok(vazias.length > 0, 'a tabela deveria ter linhas vazias em reserva');
  assert.ok(vazias.every((l) => l.every((c) => c === '')));
});

test('o pipeline completo reproduz os eventos vigentes', comArquivo, async () => {
  const { linhas } = await lerPlanilha();
  const eventos = linhas.map(normalizar).filter(Boolean);

  assert.ok(eventos.length > 0);

  // Toda linha que sobrevive tem as duas datas e o fim nao antecede o inicio.
  assert.ok(eventos.every((e) => e.inicio && e.fim && e.inicio <= e.fim));

  // "One Elevadores" tem fim anterior ao inicio e nao pode passar pela RN5.
  assert.equal(eventos.some((e) => e.nome.startsWith('One Elevadores')), false);

  // Em qualquer dia, doDia so devolve vigentes, nenhum cancelado, e cada um com
  // um marcador valido.
  for (const hoje of ['2026-12-18', '2026-12-23', '2027-01-18']) {
    for (const evento of doDia(eventos, hoje)) {
      assert.ok(evento.inicio <= hoje && hoje <= evento.fim, `${evento.nome} em ${hoje}`);
      assert.notEqual((evento.situacao || '').toLowerCase(), 'cancelado');
      assert.ok(
        ['hoje', 'comeca-hoje', 'termina-hoje', 'em-andamento'].includes(marcador(evento, hoje))
      );
    }
  }
});

test('tabela inexistente falha com mensagem útil', comArquivo, async () => {
  await assert.rejects(
    () => lerTabela(fs.readFileSync(CAMINHO), 'TabelaQueNaoExiste'),
    /nao encontrada na planilha/
  );
});

test('arquivo que não é xlsx falha sem travar', async () => {
  await assert.rejects(
    () => lerTabela(new Uint8Array(100), 'CadastroEventos'),
    /nao parece um \.xlsx/
  );
});
