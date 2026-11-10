  const comp = $('comp'), tb = $('tb'), vazio = $('vazio'), erro = $('erro');
  let DADOS = null;          // resposta do /api/admin/relatorio
  let competenciaId = null;

  const fmtMin = m => (m ?? 0).toLocaleString('pt-BR', { maximumFractionDigits: 1 });

  // Data curta (sem ano) para a tabela; o CSV mantém fmtDataHora completo.
  const fmtDataHoraCurta = (s) => {
    if (!s) return '';
    const d = new Date(s);
    if (isNaN(d)) return String(s);
    const p = n => String(n).padStart(2, '0');
    return p(d.getDate()) + '/' + p(d.getMonth() + 1) + ' ' + p(d.getHours()) + ':' + p(d.getMinutes());
  };

  function statDe(st) {
    if (st === 'Acessou') return '<span class="st ok">Acessou</span>';
    if (st === 'Não acessou') return '<span class="st na">Não acessou</span>';
    return '<span class="st off">Sem vínculo AD</span>';
  }

  function chipsNiveis(niveis) {
    return (niveis || []).map(n => '<span class="lvl">' + esc(n) + '</span>').join('') || '<span class="muted">—</span>';
  }

  function render() {
    if (!DADOS) return;
    const linhas = DADOS.linhas || [];
    const acessou = linhas.filter(l => l.status === 'Acessou').length;
    const nao = linhas.filter(l => l.status === 'Não acessou').length;
    const sem = linhas.filter(l => l.status !== 'Acessou' && l.status !== 'Não acessou').length;
    $('tcount').innerHTML = linhas.length.toLocaleString('pt-BR') + ' gestores · '
      + '<span class="st ok">' + acessou + ' acessaram</span> '
      + '<span class="st na">' + nao + ' não acessaram</span> '
      + '<span class="st off">' + sem + ' sem vínculo</span>';
    vazio.hidden = linhas.length > 0;
    vazio.innerHTML = linhas.length ? '' :
      '<b>Relatório vazio.</b><br>Nenhuma pessoa-líder foi encontrada para esta competência.';

    tb.innerHTML = linhas.map(l => {
      const na = l.status === 'Não acessou';
      return '<tr' + (na ? ' class="row-na"' : '') + '>' +
        '<td><span class="pessoa">' + esc(l.pessoa || l.normNome) + '</span></td>' +
        '<td>' + chipsNiveis(l.niveis) + '</td>' +
        '<td class="num">' + (l.numeroSecoes ?? 0).toLocaleString('pt-BR') + '</td>' +
        '<td class="num mono">' + (l.extrasMinutosNaArea ?? 0).toLocaleString('pt-BR') + '</td>' +
        '<td>' + (l.vinculo ? '<span class="vin">' + esc(l.vinculo) + '</span>' : '<span class="muted">—</span>') + '</td>' +
        '<td class="num">' + (l.sessoes ?? 0).toLocaleString('pt-BR') + '</td>' +
        '<td class="num">' + (l.eventos ?? 0).toLocaleString('pt-BR') + '</td>' +
        '<td class="num' + (l.tentativas ? ' mono' : '') + '" title="Tentativas de acesso (falhas)">' +
          (l.tentativas ? '<strong>' + l.tentativas.toLocaleString('pt-BR') + '</strong>' : '0') + '</td>' +
        '<td class="num mono">' + fmtMin(l.minutosTotal) + '</td>' +
        '<td class="mono">' + esc(fmtDataHoraCurta(l.primeiroAcesso)) + '</td>' +
        '<td class="mono">' + esc(fmtDataHoraCurta(l.ultimoAcesso)) + '</td>' +
        '<td>' + statDe(l.status) + '</td>' +
      '</tr>';
    }).join('');
  }

  function atualizarHead() {
    if (!DADOS) return;
    const c = DADOS.competencia;
    $('rel-head').innerHTML = c
      ? 'Período de apuração: <b>' + esc(fmtData(c.periodoInicio)) + '</b> a <b>' + esc(fmtData(c.periodoFim)) + '</b>'
        + ' · competência importada em <b>' + esc(fmtDataHora(DADOS.janelaDisponibilidade && DADOS.janelaDisponibilidade.importadaEm)) + '</b>'
        + (c.nome ? ' · <b>' + esc(c.nome) + '</b>' : '')
      : '';
  }

  async function carregarCompetencias() {
    const lista = await api('/api/competencias');
    const cur = comp.value;
    comp.innerHTML = lista.map(c => '<option value="' + esc(c.id) + '"' + (c.ativa ? ' data-ativa="1"' : '') + '>' + esc(c.nome) + '</option>').join('')
      || '<option value="">—</option>';
    if (!lista.length) {
      vazio.hidden = false;
      vazio.innerHTML = '<b>Nenhuma competência cadastrada.</b><br>Importe uma planilha em <a class="link" href="import.html">Importar</a> para gerar o relatório.';
      $('tcount').textContent = '';
      return;
    }
    const ativa = lista.find(c => c.ativa);
    const fromUrl = param('comp');
    comp.value = lista.some(c => String(c.id) === fromUrl) ? fromUrl
      : (lista.some(c => String(c.id) === cur) ? cur : (ativa ? ativa.id : lista[0].id));
    await carregarRelatorio();
  }

  async function carregarRelatorio() {
    aviso(erro, '', '');
    const id = comp.value;
    competenciaId = id ? Number(id) : null;
    if (!competenciaId) { DADOS = null; render(); return; }
    setParam('comp', id);
    try {
      DADOS = await api('/api/admin/relatorio' + qs({ competenciaId }));
      const nomeComp = comp.options[comp.selectedIndex]?.textContent || String(competenciaId);
      $('tool-note').textContent = 'Relatório da competência ' + nomeComp + '.';
      atualizarHead();
      render();
    } catch (e) {
      DADOS = null;
      tb.innerHTML = '';
      $('tcount').textContent = '';
      vazio.hidden = false;
      vazio.innerHTML = '<b>Não foi possível carregar o relatório.</b><br>' + esc(msgDe(e) || 'Tente novamente.');
    }
  }

  $('comp').addEventListener('change', carregarRelatorio);
  $('recarregar').addEventListener('click', () => { if (comp.value) carregarRelatorio(); else carregarCompetencias(); });

  $('bt-xlsx').addEventListener('click', () => {
    if (!competenciaId) { toast('Selecione uma competência primeiro.', 'warn'); return; }
    const url = '/api/admin/relatorio.xlsx' + qs({ competenciaId });
    window.open(url, '_blank');
  });

  // Número (inclusive negativo, com separador pt-BR) não é fórmula: sem prefixo.
  // Demais células iniciadas por = + - @ TAB ou CR viram texto com prefixo '.
  const NUMERO_CSV = /^-?\d+([.,]\d+)*$/;
  const seguroCsv = v => {
    if (typeof v === 'number') return String(v);
    const s = String(v ?? '');
    if (NUMERO_CSV.test(s)) return s;
    return /^[=+\-@\t\r]/.test(s) ? "'" + s : s;
  };

  function exportarCSV() {
    if (!DADOS) { toast('Carregue o relatório antes de exportar.', 'warn'); return; }
    const cab = ['Pessoa', 'Níveis', 'Nº seções', 'Extras (min)', 'Vínculo (sam)', 'Sessões',
      'Eventos', 'Tentativas', 'Minutos total', 'Primeiro acesso', 'Último acesso', 'Status'];
    const linhas = (DADOS.linhas || []).map(l => [
      l.pessoa || l.normNome || '', (l.niveis || []).join(', '), l.numeroSecoes ?? '', l.extrasMinutosNaArea ?? '',
      l.vinculo || '', l.sessoes ?? '', l.eventos ?? '', l.tentativas ?? '', fmtMin(l.minutosTotal),
      fmtDataHora(l.primeiroAcesso), fmtDataHora(l.ultimoAcesso), l.status || ''
    ]);
    const csv = '\uFEFF' + [cab, ...linhas]
      .map(r => r.map(v => { const s = seguroCsv(v); return /[;"\n]/.test(s) ? '"' + s.replace(/"/g, '""') + '"' : s; }).join(';'))
      .join('\r\n');
    const nome = 'relatorio-' + ((DADOS.competencia && DADOS.competencia.nome) || 'competencia').replace(/\//g, '-') + '.csv';
    const a = document.createElement('a');
    a.href = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
    a.download = nome;
    document.body.appendChild(a); a.click(); a.remove();
  }
  $('bt-csv').addEventListener('click', exportarCSV);

  iniciar('relatorio').then(carregarCompetencias).catch(() => {});
