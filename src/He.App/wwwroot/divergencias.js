/* Aba "Divergências de Jornadas" — ocorrências de CLT por tipo.
   Self-contained: define window.DIV consumido por painel.js (go('p5')). */
(function () {
  'use strict';

  const $ = id => document.getElementById(id);
  const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  const INTL = new Intl.NumberFormat('pt-BR');

  const IND = [
    {k:'extras', nome:'Extras acima de 2h', unid:'ocorrências', cor:'#1e7a3c', tip:'CLT art. 59 — excesso habitual configura risco trabalhista'},
    {k:'intra',  nome:'Intrajornada',       unid:'ocorrências', cor:'#3b82c4', tip:'CLT art. 71 — intervalo mínimo de 1h para jornada >6h'},
    {k:'dias7',  nome:'7+ dias sem folga',  unid:'ocorrências', cor:'#1f4e79', tip:'CLT art. 67 — repouso semanal remunerado obrigatório'},
    {k:'inter',  nome:'Interjornada',       unid:'ocorrências', cor:'#7cb342', tip:'CLT art. 66 — mínimo 11h entre jornadas'},
    {k:'batidas',nome:'Batidas incluídas',  unid:'qtd batidas', cor:'#c9a000', tip:'Registro manual — requer verificação de conformidade'},
  ];
  const BATIDAS = IND.findIndex(i => i.k === 'batidas');

  // Cada linha vale 1 ocorrência, exceto "Batidas incluídas" que vale a qtd de batidas da linha
  const pesoDe = x => x[0] === BATIDAS ? (Number(x[3]) || 0) : 1;

  async function api(url) {
    const r = await fetch(url, { credentials: 'same-origin' });
    if (r.status === 401) { location.href = 'login.html'; throw new Error('401'); }
    if (r.status === 403) { location.href = 'sem-acesso.html'; throw new Error('403'); }
    if (r.status === 404) return null;
    if (!r.ok) throw new Error(r.status);
    return r.json();
  }

  let D = null;
  let turno = '';
  let tipoSel = -1;
  let gerFiltro = '';
  let supFiltro = '';
  let colSel = '';
  let sortK = 't', sortAsc = false, pg = 0;
  const PER = 30;
  let carregando = false;
  const charts = {};

  function cssVar(n) { return getComputedStyle(document.documentElement).getPropertyValue(n).trim(); }
  function tema() {
    return {
      ink: cssVar('--ink') || '#13313A',
      ink3: cssVar('--ink-3') || '#5A7178',
      line: cssVar('--line') || '#DCE6E8',
      teal: cssVar('--bar') || '#0F6A7A',
    };
  }

  function chart(id) {
    const el = $(id);
    if (!el) return null;
    if (!charts[id]) charts[id] = echarts.init(el, null, { renderer: 'canvas' });
    return charts[id];
  }

  async function carregar() {
    if (carregando) return;
    carregando = true;
    try { D = await api('/api/divergencias'); } catch { D = null; }
    finally { carregando = false; }
    if (!D) {
      $('divPeriodo').textContent = '';
      $('divKpis').innerHTML = '<div class="empty">Nenhuma divergência importada. A Auditoria pode importar em <a class="link" href="admin/import.html">Administração</a>.</div>';
      return;
    }
    const dataBr = s => (s || '').slice(0, 10).split('-').reverse().join('/');
    $('divPeriodo').textContent = 'Período das divergências: ' + dataBr(D.competencia.periodoInicio) + ' a ' + dataBr(D.competencia.periodoFim);
    render();
  }

  function rows() {
    if (!D) return [];
    let r = D.rows;
    if (turno) r = r.filter(x => {
      const p = D.people[x[1]];
      return p && p[5] === turno;
    });
    if (tipoSel >= 0) r = r.filter(x => x[0] === tipoSel);
    if (gerFiltro) r = r.filter(x => {
      const p = D.people[x[1]];
      return p && D.gers[p[4]] === gerFiltro;
    });
    if (supFiltro) r = r.filter(x => {
      const p = D.people[x[1]];
      return p && D.sups[p[3]] === supFiltro;
    });
    return r;
  }

  function render() {
    renderKpis();
    renderGer();
    renderCharts();
    renderSup();
    renderMatrix();
    renderTabela();
    renderDetalhe();
  }

  function renderKpis() {
    const base = turno ? D.rows.filter(x => { const p = D.people[x[1]]; return p && p[5] === turno; }) : D.rows;
    const el = $('divKpis');
    el.innerHTML = IND.map((ind, i) => {
      const cnt = base.reduce((a, x) => x[0] === i ? a + pesoDe(x) : a, 0);
      const on = tipoSel === i;
      return '<div class="kpi" data-k="' + i + '" data-cor="' + esc(ind.cor) + '" role="button" tabindex="0" aria-pressed="' + on + '">' +
        '<div class="lbl">' + esc(ind.nome) + '</div>' +
        '<div class="val mono">' + INTL.format(cnt) + '</div>' +
        '<div class="sub">' + esc(ind.unid) + '</div>' +
        '<div class="tip" title="' + esc(ind.tip) + '">' + esc(ind.tip) + '</div>' +
        '</div>';
    }).join('');
    el.querySelectorAll('.kpi[data-k]').forEach(b => {
      b.style.setProperty('--k', b.dataset.cor);
      b.addEventListener('click', () => {
        const idx = Number(b.dataset.k);
        tipoSel = tipoSel === idx ? -1 : idx;
        gerFiltro = ''; supFiltro = ''; colSel = ''; pg = 0;
        render();
      });
    });
  }

  function renderGer() {
    const r = rows();
    const m = new Map();
    r.forEach(x => {
      const p = D.people[x[1]];
      if (!p) return;
      const g = D.gers[p[4]] || '';
      if (g) m.set(g, (m.get(g) || 0) + pesoDe(x));
    });
    const arr = [...m.entries()].sort((a, b) => b[1] - a[1]);
    const el = $('divGer');
    el.innerHTML = '';
    if (!arr.length) { el.innerHTML = '<div class="empty">Sem dados.</div>'; return; }
    const max = arr[0][1];
    arr.forEach(([k, v]) => {
      const b = document.createElement('button');
      b.type = 'button';
      b.className = 'brow' + (gerFiltro === k ? ' hot' : '');
      b.innerHTML = '<span class="nm" title="' + esc(k) + '">' + esc(k) + '</span>' +
        '<span class="tk"><i></i></span>' +
        '<span class="hv mono">' + INTL.format(v) + '</span>';
      b.querySelector('.tk i').style.width = (v / max * 100).toFixed(1) + '%';
      b.addEventListener('click', () => {
        gerFiltro = gerFiltro === k ? '' : k;
        supFiltro = ''; colSel = ''; pg = 0;
        render();
      });
      el.appendChild(b);
    });
  }

  function parseRowDate(dateStr) {
    const [dd, mm, yyyy] = dateStr.split('/');
    return new Date(+yyyy, +mm - 1, +dd);
  }

  function renderCharts() {
    if (typeof echarts === 'undefined') return;
    const t = tema();
    const r = rows();
    const cor = tipoSel >= 0 ? IND[tipoSel].cor : t.teal;

    // Evolução diária
    const porDia = new Map();
    r.forEach(x => { const d = x[2]; porDia.set(d, (porDia.get(d) || 0) + pesoDe(x)); });
    const dias = [...porDia.entries()].sort((a, b) => parseRowDate(a[0]) - parseRowDate(b[0]));
    chart('divChartDia')?.setOption({
      color: [cor],
      textStyle: { fontFamily: "Archivo, 'Segoe UI', system-ui, sans-serif", color: t.ink },
      grid: { left: 8, right: 12, top: 16, bottom: 8, containLabel: true },
      tooltip: { trigger: 'axis' },
      xAxis: { type: 'category', data: dias.map(d => d[0]), axisLine: { lineStyle: { color: t.line } }, axisLabel: { fontSize: 10, rotate: 45 } },
      yAxis: { type: 'value', splitLine: { lineStyle: { color: t.line } } },
      series: [{ type: 'bar', data: dias.map(d => d[1]), itemStyle: { color: cor, borderRadius: [3, 3, 0, 0] } }],
    }, true);

    // Dia da semana
    const DOW_ORD = ['Segunda', 'Terça', 'Quarta', 'Quinta', 'Sexta', 'Sábado', 'Domingo'];
    const DOW_NAMES = ['Domingo', 'Segunda', 'Terça', 'Quarta', 'Quinta', 'Sexta', 'Sábado'];
    const porDow = new Map();
    r.forEach(x => {
      const dt = parseRowDate(x[2]);
      const dow = DOW_NAMES[dt.getDay()];
      porDow.set(dow, (porDow.get(dow) || 0) + pesoDe(x));
    });
    const dowData = DOW_ORD.map(d => [d, porDow.get(d) || 0]);
    chart('divChartDow')?.setOption({
      color: [cor],
      textStyle: { fontFamily: "Archivo, 'Segoe UI', system-ui, sans-serif", color: t.ink },
      grid: { left: 8, right: 12, top: 16, bottom: 8, containLabel: true },
      tooltip: { trigger: 'axis' },
      xAxis: { type: 'category', data: dowData.map(d => d[0]), axisLine: { lineStyle: { color: t.line } } },
      yAxis: { type: 'value', splitLine: { lineStyle: { color: t.line } } },
      series: [{ type: 'bar', data: dowData.map(d => d[1]), itemStyle: { color: cor, borderRadius: [3, 3, 0, 0] } }],
    }, true);
  }

  function renderSup() {
    const r = rows();
    const m = new Map();
    r.forEach(x => {
      const p = D.people[x[1]];
      if (!p) return;
      const s = D.sups[p[3]] || '';
      if (s) m.set(s, (m.get(s) || 0) + pesoDe(x));
    });
    const arr = [...m.entries()].sort((a, b) => b[1] - a[1]).slice(0, 12);
    const el = $('divSup');
    el.innerHTML = '';
    if (!arr.length) { el.innerHTML = '<div class="empty">Sem dados.</div>'; return; }
    const max = arr[0][1];
    arr.forEach(([k, v]) => {
      const b = document.createElement('button');
      b.type = 'button';
      b.className = 'brow' + (supFiltro === k ? ' hot' : '');
      b.innerHTML = '<span class="nm" title="' + esc(k) + '">' + esc(k) + '</span>' +
        '<span class="tk"><i></i></span>' +
        '<span class="hv mono">' + INTL.format(v) + '</span>';
      b.querySelector('.tk i').style.width = (v / max * 100).toFixed(1) + '%';
      b.addEventListener('click', () => {
        supFiltro = supFiltro === k ? '' : k;
        colSel = ''; pg = 0;
        render();
      });
      el.appendChild(b);
    });
  }

  function renderMatrix() {
    const r = turno ? D.rows.filter(x => { const p = D.people[x[1]]; return p && p[5] === turno; }) : D.rows;
    const m = new Map();
    r.forEach(x => {
      const p = D.people[x[1]];
      if (!p) return;
      const g = D.gers[p[4]] || '(sem gerência)';
      if (!m.has(g)) m.set(g, [0, 0, 0, 0, 0]);
      m.get(g)[x[0]] += pesoDe(x);
    });
    const arr = [...m.entries()].map(([g, c]) => ({ g, c, t: c.reduce((a, b) => a + b, 0) }));
    arr.sort((a, b) => b.t - a.t);
    const maxT = arr.length ? Math.max(...arr.map(x => x.t)) : 1;

    const el = $('divMatrix');
    el.innerHTML =
      '<thead><tr><th>Gerência</th>' + IND.map(i => '<th>' + esc(i.nome) + '</th>').join('') + '<th>Total</th></tr></thead>' +
      '<tbody>' + arr.map(x => '<tr class="matrix-click" data-g="' + esc(x.g) + '">' +
        '<td>' + esc(x.g) + '</td>' +
        x.c.map((v) => '<td class="num heat" data-h="' + (v / (maxT || 1)).toFixed(3) + '">' + INTL.format(v) + '</td>').join('') +
        '<td class="num mono"><strong>' + INTL.format(x.t) + '</strong></td>' +
      '</tr>').join('') + '</tbody>' +
      '<tfoot><tr><td>Total</td>' +
        IND.map((_, i) => '<td class="num">' + INTL.format(arr.reduce((a, x) => a + x.c[i], 0)) + '</td>').join('') +
        '<td class="num mono"><strong>' + INTL.format(arr.reduce((a, x) => a + x.t, 0)) + '</strong></td></tr></tfoot>';

    el.querySelectorAll('.heat[data-h]').forEach(td => td.style.setProperty('--h', td.dataset.h));
    el.querySelectorAll('.matrix-click').forEach(tr => tr.addEventListener('click', () => {
      gerFiltro = tr.dataset.g || '';
      supFiltro = ''; colSel = ''; pg = 0;
      render();
    }));
  }

  function renderTabela() {
    const r = rows();
    const agg = new Map();
    r.forEach(x => {
      const chapa = x[1];
      if (!agg.has(chapa)) agg.set(chapa, [0, 0, 0, 0, 0]);
      agg.get(chapa)[x[0]] += pesoDe(x);
    });
    let list = [...agg.entries()].map(([chapa, c]) => {
      const p = D.people[chapa];
      return {
        chapa,
        n: p ? p[0] : chapa,
        sec: p ? D.secs[p[1]] || '' : '',
        fun: p ? D.funs[p[2]] || '' : '',
        turno: p ? p[5] || '' : '',
        g: p ? D.gers[p[4]] || '' : '',
        s: p ? D.sups[p[3]] || '' : '',
        e: c[0], i: c[1], d: c[2], r: c[3], b: c[4],
        t: c.reduce((a, b) => a + b, 0),
      };
    });
    const q = ($('divQ')?.value || '').trim().toLowerCase();
    if (q) list = list.filter(x => (x.n + ' ' + x.chapa + ' ' + x.g + ' ' + x.s + ' ' + x.sec).toLowerCase().includes(q));
    list.sort((a, b) => {
      const A = a[sortK], B = b[sortK];
      return (typeof A === 'string' ? A.localeCompare(B) : A - B) * (sortAsc ? 1 : -1);
    });
    const pages = Math.max(1, Math.ceil(list.length / PER));
    pg = Math.min(pg, pages - 1);
    const slice = list.slice(pg * PER, pg * PER + PER);

    $('divTb').innerHTML = slice.map(x => '<tr class="row-click" data-c="' + esc(x.chapa) + '">' +
      '<td><strong>' + esc(x.n) + '</strong><br><span class="cell-sub">Chapa ' + esc(x.chapa) + ' · ' + esc(x.fun) + ' · ' + esc(x.sec) + (x.turno ? ' · ' + esc(x.turno) : '') + '</span></td>' +
      '<td>' + esc(x.g) + '<br><span class="cell-sub">' + esc(x.s) + '</span></td>' +
      '<td class="num mono">' + (x.e || '') + '</td>' +
      '<td class="num mono">' + (x.i || '') + '</td>' +
      '<td class="num mono">' + (x.r || '') + '</td>' +
      '<td class="num mono">' + (x.d || '') + '</td>' +
      '<td class="num mono">' + (x.b || '') + '</td>' +
      '<td class="num mono"><strong>' + INTL.format(x.t) + '</strong></td>' +
    '</tr>').join('') || '<tr><td colspan="8" class="empty">Nenhum colaborador encontrado.</td></tr>';

    $('divTcount').textContent = INTL.format(list.length) + ' colaboradores';
    $('divPinfo').textContent = 'Página ' + (pg + 1) + ' de ' + pages;
    $('divPrev').disabled = pg === 0;
    $('divNext').disabled = pg >= pages - 1;
  }

  function renderDetalhe() {
    const card = $('divDetCard');
    if (!colSel) { card.classList.add('hidden'); return; }
    card.classList.remove('hidden');
    const p = D.people[colSel];
    $('divDetTitle').textContent = 'Detalhamento — ' + (p ? p[0] : colSel);
    $('divDetHint').textContent = p
      ? 'Chapa ' + colSel + ' · ' + (D.secs[p[1]] || '') + ' · Turno ' + (p[5] || '—')
      : '';
    const r = (turno ? D.rows.filter(x => { const pp = D.people[x[1]]; return pp && pp[5] === turno; }) : D.rows)
      .filter(x => x[1] === colSel);
    $('divDetTb').innerHTML = r.map(x =>
      '<tr><td class="mono">' + esc(x[2]) + '</td>' +
      '<td>' + esc(IND[x[0]]?.nome || '?') + '</td>' +
      '<td>' + esc(x[3]) + '</td></tr>'
    ).join('') || '<tr><td colspan="3" class="empty">Sem ocorrências.</td></tr>';
  }

  // Event listeners
  document.addEventListener('click', e => {
    const seg = e.target.closest('#p5 .seg button');
    if (seg) {
      turno = seg.dataset.v;
      seg.parentNode.querySelectorAll('button').forEach(b => b.setAttribute('aria-pressed', String(b === seg)));
      tipoSel = -1; gerFiltro = ''; supFiltro = ''; colSel = ''; pg = 0;
      render();
      return;
    }
    const tr = e.target.closest('#divTb tr[data-c]');
    if (tr) {
      colSel = tr.dataset.c;
      renderDetalhe();
      $('divDetCard').scrollIntoView({ behavior: 'smooth', block: 'start' });
      return;
    }
  });

  $('divQ')?.addEventListener('input', () => { pg = 0; renderTabela(); });
  $('divPrev')?.addEventListener('click', () => { pg--; renderTabela(); });
  $('divNext')?.addEventListener('click', () => { pg++; renderTabela(); });

  // Sort
  document.querySelectorAll('th[data-dk] button').forEach(btn => btn.addEventListener('click', () => {
    const th = btn.closest('th');
    const k = th.dataset.dk;
    if (sortK === k) sortAsc = !sortAsc; else { sortK = k; sortAsc = k === 'n' || k === 'g'; }
    pg = 0;
    renderTabela();
  }));

  let resizeTimer = null;
  window.addEventListener('resize', () => {
    clearTimeout(resizeTimer);
    resizeTimer = setTimeout(() => Object.values(charts).forEach(c => c.resize()), 150);
  });

  window.DIV = {
    abrir() {
      if (!D) carregar();
      else Object.values(charts).forEach(c => c.resize());
    },
  };
})();
