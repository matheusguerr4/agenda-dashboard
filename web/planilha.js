/*
 * Leitor de .xlsx para o browser — sem biblioteca.
 *
 * Existe porque a API de workbook do Excel no Graph exige, segundo a referencia
 * de List rows, permissao DELEGADA Files.ReadWrite: escrita em tudo que a
 * pessoa escreve, para alimentar uma tela somente leitura. Baixar o arquivo por
 * GET /drives/{driveId}/items/{itemId}/content exige apenas Files.Read.All.
 *
 * O que este modulo entrega e exatamente o que a Excel API entregaria: as
 * linhas da tabela nomeada como matriz de valores, numeros como numeros e datas
 * como serial do Excel. Por isso normalizar() em eventos.js nao muda, e os
 * testes das regras puras continuam valendo sem um ajuste sequer.
 *
 * Um .xlsx e um zip de XML. Sao tres passos: ler o diretorio central do zip,
 * inflar as tres entradas que interessam, e extrair as celulas do intervalo da
 * tabela. DecompressionStream e nativo no browser e no Node >= 18.
 */

// ===========================================================================
// Zip
// ===========================================================================

const ASSIN_EOCD = 0x06054b50;
const ASSIN_CABECALHO_LOCAL = 0x04034b50;
const ASSIN_DIRETORIO = 0x02014b50;

/*
 * O End Of Central Directory fica no fim do arquivo, mas depois dele pode haver
 * ate 64 KB de comentario — por isso a varredura e de tras para frente em vez
 * de uma leitura em offset fixo.
 */
function acharEocd(view) {
  const minimo = Math.max(0, view.byteLength - 66560);

  for (let i = view.byteLength - 22; i >= minimo; i--) {
    if (view.getUint32(i, true) === ASSIN_EOCD) return i;
  }

  throw new Error('Arquivo nao parece um .xlsx: fim do diretorio do zip nao encontrado.');
}

/** Indexa as entradas do zip sem descompactar nada ainda. */
function lerDiretorio(bytes) {
  const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
  const eocd = acharEocd(view);
  const total = view.getUint16(eocd + 10, true);
  let offset = view.getUint32(eocd + 16, true);

  if (offset === 0xffffffff) {
    throw new Error('Zip64 nao suportado — a planilha cresceu demais para este leitor.');
  }

  const entradas = new Map();

  for (let i = 0; i < total; i++) {
    if (view.getUint32(offset, true) !== ASSIN_DIRETORIO) {
      throw new Error('Diretorio do zip corrompido.');
    }

    const metodo = view.getUint16(offset + 10, true);
    const tamanhoComprimido = view.getUint32(offset + 20, true);
    const tamanhoNome = view.getUint16(offset + 28, true);
    const tamanhoExtra = view.getUint16(offset + 30, true);
    const tamanhoComentario = view.getUint16(offset + 32, true);
    const offsetLocal = view.getUint32(offset + 42, true);

    const nome = new TextDecoder().decode(
      bytes.subarray(offset + 46, offset + 46 + tamanhoNome)
    );

    entradas.set(nome, { metodo, tamanhoComprimido, offsetLocal });
    offset += 46 + tamanhoNome + tamanhoExtra + tamanhoComentario;
  }

  return { bytes, view, entradas };
}

/*
 * O cabecalho local repete nome e extra com tamanhos PROPRIOS, que podem diferir
 * dos do diretorio central. Ler os tamanhos daqui, e nao reaproveitar os de la,
 * e o detalhe que mais quebra leitor de zip escrito a mao.
 */
async function inflar(zip, nome) {
  const entrada = zip.entradas.get(nome);
  if (!entrada) throw new Error(`Entrada ausente no .xlsx: ${nome}`);

  const { view, bytes } = zip;
  const base = entrada.offsetLocal;

  if (view.getUint32(base, true) !== ASSIN_CABECALHO_LOCAL) {
    throw new Error(`Cabecalho local invalido para ${nome}.`);
  }

  const inicio =
    base + 30 + view.getUint16(base + 26, true) + view.getUint16(base + 28, true);
  const dados = bytes.subarray(inicio, inicio + entrada.tamanhoComprimido);

  // 0 = armazenado sem compressao, 8 = deflate. Excel usa 8.
  if (entrada.metodo === 0) return new TextDecoder().decode(dados);

  if (entrada.metodo !== 8) {
    throw new Error(`Metodo de compressao ${entrada.metodo} nao suportado em ${nome}.`);
  }

  const fluxo = new Blob([dados]).stream().pipeThrough(new DecompressionStream('deflate-raw'));
  return new Response(fluxo).text();
}

// ===========================================================================
// XML
//
// O XML do Excel e gerado por maquina e rigorosamente uniforme, entao extrair
// por expressao regular e seguro aqui e funciona igual no browser e no Node —
// DOMParser nao existe no Node, e carregar um parser so para isto seria
// desproporcional.
// ===========================================================================

const ENTIDADES = { amp: '&', lt: '<', gt: '>', quot: '"', apos: "'" };

function decodificar(texto) {
  return texto.replace(/&(#x?[0-9a-fA-F]+|[a-z]+);/g, (bruto, corpo) => {
    if (corpo[0] === '#') {
      const codigo =
        corpo[1] === 'x' || corpo[1] === 'X'
          ? parseInt(corpo.slice(2), 16)
          : parseInt(corpo.slice(1), 10);
      return Number.isFinite(codigo) ? String.fromCodePoint(codigo) : bruto;
    }
    return ENTIDADES[corpo] ?? bruto;
  });
}

const atributo = (tag, nome) => tag.match(new RegExp(`${nome}="([^"]*)"`))?.[1] ?? null;

/** Concatena os <t> de cada <si> — texto com formatacao mista vem quebrado em varios. */
function lerStringsCompartilhadas(xml) {
  return [...xml.matchAll(/<si>([\s\S]*?)<\/si>/g)].map((si) =>
    decodificar([...si[1].matchAll(/<t[^>]*>([\s\S]*?)<\/t>/g)].map((t) => t[1]).join(''))
  );
}

// ===========================================================================
// Planilha
// ===========================================================================

/** "A" -> 0, "I" -> 8, "AA" -> 26 */
function indiceDeColuna(letras) {
  let indice = 0;
  for (const letra of letras) indice = indice * 26 + (letra.charCodeAt(0) - 64);
  return indice - 1;
}

/** "A8:I106" -> { colunaInicial, colunaFinal, linhaInicial, linhaFinal } */
function lerIntervalo(ref) {
  const [de, ate] = ref.split(':');
  const partes = (celula) => {
    const [, letras, numero] = celula.match(/^([A-Z]+)(\d+)$/);
    return { coluna: indiceDeColuna(letras), linha: Number(numero) };
  };

  const a = partes(de);
  const b = partes(ate ?? de);

  return {
    colunaInicial: a.coluna,
    colunaFinal: b.coluna,
    linhaInicial: a.linha,
    linhaFinal: b.linha,
  };
}

/*
 * Converte uma celula para o mesmo tipo que a Excel API devolveria:
 *   - sem atributo t: numero (datas chegam aqui, como serial)
 *   - t="s": indice na tabela de strings compartilhadas
 *   - t="str" / t="inlineStr": texto literal
 *   - t="b": booleano
 * Celula vazia vira '' — e o que a Excel API tambem devolve.
 */
function valorDaCelula(tag, conteudo, strings) {
  if (conteudo === null) return '';

  const tipo = atributo(tag, 't');

  if (tipo === 'inlineStr') {
    return decodificar(
      [...conteudo.matchAll(/<t[^>]*>([\s\S]*?)<\/t>/g)].map((t) => t[1]).join('')
    );
  }

  const bruto = conteudo.match(/<v>([\s\S]*?)<\/v>/)?.[1];
  if (bruto === undefined) return '';

  if (tipo === 's') return strings[Number(bruto)] ?? '';
  if (tipo === 'str') return decodificar(bruto);
  if (tipo === 'b') return bruto === '1';

  const numero = Number(bruto);
  return Number.isFinite(numero) ? numero : decodificar(bruto);
}

/** Monta a matriz de celulas do intervalo, preenchendo buracos com ''. */
function extrairIntervalo(xmlAba, intervalo, strings) {
  const largura = intervalo.colunaFinal - intervalo.colunaInicial + 1;
  const altura = intervalo.linhaFinal - intervalo.linhaInicial + 1;

  const grade = Array.from({ length: altura }, () => Array.from({ length: largura }, () => ''));

  // Casa <c .../> e <c ...>...</c> na mesma passada.
  for (const [, tag, conteudo] of xmlAba.matchAll(/<c\b([^>]*?)(?:\/>|>([\s\S]*?)<\/c>)/g)) {
    const ref = atributo(tag, 'r');
    if (!ref) continue;

    const [, letras, numero] = ref.match(/^([A-Z]+)(\d+)$/) ?? [];
    if (!letras) continue;

    const linha = Number(numero) - intervalo.linhaInicial;
    const coluna = indiceDeColuna(letras) - intervalo.colunaInicial;

    if (linha < 0 || linha >= altura || coluna < 0 || coluna >= largura) continue;

    grade[linha][coluna] = valorDaCelula(tag, conteudo ?? null, strings);
  }

  return grade;
}

/*
 * Resolve em qual aba a tabela vive, seguindo a cadeia de relacionamentos do
 * pacote: worksheets/_rels/sheetN.xml.rels aponta para ../tables/tableM.xml.
 *
 * Seguir a cadeia em vez de fixar "sheet2.xml" e o que cumpre a RN1: mover a
 * aba de lugar na planilha nao pode quebrar o painel.
 */
async function acharAbaDaTabela(zip, arquivoTabela) {
  const alvo = arquivoTabela.replace('xl/', '');

  for (const nome of zip.entradas.keys()) {
    if (!/^xl\/worksheets\/_rels\/.+\.rels$/.test(nome)) continue;

    const xml = await inflar(zip, nome);
    if (!xml.includes(alvo.replace('tables/', ''))) continue;

    return nome.replace('_rels/', '').replace(/\.rels$/, '');
  }

  throw new Error(`Nenhuma aba referencia ${arquivoTabela}.`);
}

/**
 * Le a tabela nomeada e devolve as linhas de dados no formato da Excel API.
 *
 * @param {ArrayBuffer|Uint8Array} arquivo conteudo do .xlsx
 * @param {string} nomeTabela nome da tabela (RN1 — nunca intervalo fixo)
 * @returns {Promise<{colunas: string[], linhas: Array<Array<string|number|boolean>>}>}
 */
async function lerTabela(arquivo, nomeTabela) {
  const bytes = arquivo instanceof Uint8Array ? arquivo : new Uint8Array(arquivo);
  const zip = lerDiretorio(bytes);

  let arquivoTabela = null;
  let definicao = null;

  for (const nome of zip.entradas.keys()) {
    if (!/^xl\/tables\/.+\.xml$/.test(nome)) continue;

    const xml = await inflar(zip, nome);
    const tag = xml.match(/<table\b[^>]*>/)?.[0];
    if (!tag || atributo(tag, 'name') !== nomeTabela) continue;

    arquivoTabela = nome;
    definicao = { tag, xml };
    break;
  }

  if (!definicao) {
    throw new Error(`Tabela '${nomeTabela}' nao encontrada na planilha.`);
  }

  const ref = atributo(definicao.tag, 'ref');
  if (!ref) throw new Error(`Tabela '${nomeTabela}' sem intervalo (ref).`);

  const colunas = [...definicao.xml.matchAll(/<tableColumn\b[^>]*>/g)]
    .map((m) => decodificar(atributo(m[0], 'name') ?? ''));

  const aba = await acharAbaDaTabela(zip, arquivoTabela);

  // sharedStrings e opcional: planilha so com numeros nao gera o arquivo.
  const strings = zip.entradas.has('xl/sharedStrings.xml')
    ? lerStringsCompartilhadas(await inflar(zip, 'xl/sharedStrings.xml'))
    : [];

  const grade = extrairIntervalo(await inflar(zip, aba), lerIntervalo(ref), strings);

  // A primeira linha do ref e o cabecalho — a Excel API tambem nao a devolve.
  return { colunas, linhas: grade.slice(1) };
}

if (typeof module !== 'undefined') {
  module.exports = {
    lerTabela,
    lerIntervalo,
    indiceDeColuna,
    decodificar,
    lerStringsCompartilhadas,
  };
}
