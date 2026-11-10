// Verificação sem navegador: extrai seguroCsv de evolucao.js e admin/relatorio.js
// (o código de produção, não uma cópia) e confere os casos de CSV.
// Uso: node tests/He.App.E2E/checks/seguro-csv.check.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const wwwroot = path.join(here, '..', '..', '..', 'src', 'He.App', 'wwwroot');

function carregarSeguroCsv(arquivo) {
  const fonte = fs.readFileSync(path.join(wwwroot, arquivo), 'utf8').replace(/\r\n/g, '\n');
  const inicio = fonte.indexOf('const NUMERO_CSV');
  assert.notEqual(inicio, -1, `${arquivo}: bloco NUMERO_CSV não encontrado`);
  const fim = fonte.indexOf('\n  };\n', inicio);
  assert.notEqual(fim, -1, `${arquivo}: fim de seguroCsv não encontrado`);
  const bloco = fonte.slice(inicio, fim + '\n  };'.length);
  return new Function(`${bloco}\nreturn seguroCsv;`)();
}

const CASOS = [
  // número: nunca vira fórmula, inclusive negativo
  [-1234.5, '-1234.5'],
  [0, '0'],
  ['-1234,5', '-1234,5'],
  ['-1.234,56', '-1.234,56'],
  ['1234', '1234'],
  // texto que começa com = + - @ TAB CR: prefixo '
  ['-1+2', "'-1+2"],
  ['=SUM(A1)', "'=SUM(A1)"],
  ['@cmd', "'@cmd"],
  ['+5', "'+5"],
  ['--1', "'--1"],
  ['-', "'-"],
  ['\tx', "'\tx"],
  ['\rx', "'\rx"],
  // texto comum e vazios: sem alteração
  ['Maria', 'Maria'],
  ['', ''],
  [null, ''],
  [undefined, ''],
];

const arquivos = ['evolucao.js', path.join('admin', 'relatorio.js')];
let total = 0;
for (const arquivo of arquivos) {
  const seguroCsv = carregarSeguroCsv(arquivo);
  for (const [entrada, esperado] of CASOS) {
    assert.equal(seguroCsv(entrada), esperado, `${arquivo}: seguroCsv(${JSON.stringify(entrada)})`);
    total++;
  }
  console.log(`ok ${arquivo}: ${CASOS.length} casos`);
}
console.log(`total: ${total} asserções passaram`);
