import ExcelJS from 'exceljs';

export const SECOES = {
  almo: 'SEALM - SERVICO DE ALMOXARIFADO E MEDICAMENTOS',
  enf: 'SEENF - SERVICO DE ENFERMAGEM',
};

export const LIDER_ALMO = 'ANDERSON DA SILVA FERNANDES';
export const LIDER_ENF = 'MARIA APARECIDA SOUZA';

export const SID_EDUARDO = 'S-1-5-21-dev-eduardo';
export const COMPETENCIA = { nome: 'Setembro/2026', inicio: '2026-08-20', fim: '2026-09-07' };

export const DIAS_COM_DADOS = ['26/08', '27/08', '29/08'];

export async function buildFixture(): Promise<Buffer> {
  const wb = new ExcelJS.Workbook();

  const mapa = wb.addWorksheet('GESTORES POR SEÇÃO');
  mapa.addRow(['DESCRICAO SEÇÃO', 'SUPERVISOR', 'GERENCIA', 'DIRETORIA', 'Nº DE EXTRAS', 'TIPO DE CORRESPONDÊNCIA']);
  mapa.addRow([SECOES.almo, LIDER_ALMO, 'JULIANE MACHADO KILIAN SANTOS', 'LOURDES SOANE GUIMARAES ALVES', '', '']);
  mapa.addRow([SECOES.enf, LIDER_ENF, 'JULIANE MACHADO KILIAN SANTOS', 'LOURDES SOANE GUIMARAES ALVES', '', '']);
  mapa.addRow(['TOTAL', '', '', '', '', '']);

  const ex = wb.addWorksheet('EXTRAS');
  ex.addRow(['CHAPA', 'NOME', 'FUNCAO', 'DESCRICAO SEÇÃO', 'SUPERVISOR', 'GERENCIA', 'DIRETORIA', 'DATA', 'EXTRAEXECUTADO']);
  const linhas: string[][] = [
    ['021975', 'ADAMOE SILVA DE JESUS', 'MAQUEIRO', SECOES.almo, LIDER_ALMO, 'JULIANE MACHADO KILIAN SANTOS', 'LOURDES SOANE GUIMARAES ALVES', '26/08/2026', '00:32'],
    ['021975', 'ADAMOE SILVA DE JESUS', 'MAQUEIRO', SECOES.almo, LIDER_ALMO, 'JULIANE MACHADO KILIAN SANTOS', 'LOURDES SOANE GUIMARAES ALVES', '29/08/2026', '02:05'],
    ['033310', 'CARLOS A M SILVA', 'TECNICO', SECOES.almo, LIDER_ALMO, 'JULIANE MACHADO KILIAN SANTOS', 'LOURDES SOANE GUIMARAES ALVES', '26/08/2026', '01:15'],
    ['040404', 'MARIA EDUARDA LIMA', 'ENFERMEIRA', SECOES.enf, LIDER_ENF, 'JULIANE MACHADO KILIAN SANTOS', 'LOURDES SOANE GUIMARAES ALVES', '27/08/2026', '03:00'],
  ];
  linhas.forEach((l) => ex.addRow(l));

  const buf = await wb.xlsx.writeBuffer();
  return Buffer.from(buf);
}
