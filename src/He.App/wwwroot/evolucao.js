/* Aba "Evolução Mensal" — folha por competência (ECharts self-hosted).
   Self-contained: define window.EVO consumido por painel.js (go('p4')). Visível a
   auditores e gestores (tab escondida no HTML/JS para os demais); a API
   /api/admin/evolucao é quem protege de fato — e também escopa gestor à própria área. */
(function () {
  'use strict';

  const $ = id => document.getElementById(id);
  const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  const INTL_NUM = new Intl.NumberFormat('pt-BR');
  const BRL = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });
  const BRL0 = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL', maximumFractionDigits: 0 });
  const fmtHM = h => { const t = Math.round(h * 60); return Math.floor(t / 60).toLocaleString('pt-BR') + 'h' + String(t % 60).padStart(2, '0'); };
  const fmtH = h => h.toLocaleString('pt-BR', { minimumFractionDigits: 1, maximumFractionDigits: 1 }) + 'h';

  async function api(url) {
    const r = await fetch(url, { credentials: 'same-origin' });
    if (r.status === 401) { location.href = 'login.html'; throw new Error('401'); }
    if (r.status === 403) { location.href = 'sem-acesso.html'; throw new Error('403'); }
    if (r.status === 404) return null;
    if (!r.ok) throw new Error(r.status);
    return r.json();
  }

  const NOMES = { HE60: 'HE 60%', HE100: 'HE 100%', DSR: 'DSR', DIF: 'Diferenças', OUTRO: 'Outros' };
  const CORES = { HE60: '#0F6A7A', HE100: '#E8772E', DSR: '#3DBFA0', DIF: '#8A6FB0', OUTRO: '#8AA6AD' };

  let D = null;          // payload atual
  let comp = null;       // Set de ids selecionados
  let filtro = { dir: '', ger: '', sup: '' };
  let q = '';
  let carregando = false;
  const charts = {};

  function cssVar(nome) {
    return getComputedStyle(document.documentElement).getPropertyValue(nome).trim();
  }
  function tema() {
    return {
      ink: cssVar('--ink') || '#13313A',
      ink3: cssVar('--ink-3') || '#5A7178',
      line: cssVar('--line') || '#DCE6E8',
      teal: cssVar('--bar') || '#0F6A7A',
      amber: cssVar('--amber') || '#E8772E',
    };
  }

  function params() {
    const u = new URLSearchParams();
    if (comp && comp.size) [...comp].forEach(id => u.append('comp', id));
    if (filtro.dir) u.set('dir', filtro.dir);
    if (filtro.ger) u.set('ger', filtro.ger);
    if (filtro.sup) u.set('sup', filtro.sup);
    return u.toString();
  }

  async function carregar() {
    if (carregando) return;
    carregando = true;
    $('evoResumo').textContent = 'Carregando a folha…';
    try {
      D = await api('/api/admin/evolucao' + (params() ? '?' + params() : ''));
    } catch (e) {
      D = null;
    } finally {
      carregando = false;
    }
    if (D === null) {
      $('evoResumo').innerHTML = 'Nenhuma folha importada. A Auditoria pode importar as competências em <a class="link" href="admin/import.html">Administração</a>.';
      ['evk1', 'evk2', 'evk3', 'evk4'].forEach(k => $(k).textContent = '—');
      $('evoTb').innerHTML = '';
      return;
    }
    if (!comp) comp = new Set(D.selecionadas.map(nome => nomeId(nome)));
    preencherChips();
    preencherSelects();
    render();
  }

  function nomeId(nome) {
    const c = (D.competencias || []).find(x => x.Nome === nome || x.nome === nome);
    return String(c ? (c.Id ?? c.id) : nome);
  }

  function preencherChips() {
    const el = $('evoComp');
    el.innerHTML = (D.competencias || []).map(c => {
      const id = String(c.Id ?? c.id);
      const on = comp.has(id);
      return `<button type="button" class="chip" data-id="${esc(id)}" aria-pressed="${on}">${esc(c.Nome ?? c.nome)}</button>`;
    }).join('');
    el.querySelectorAll('.chip').forEach(b => b.addEventListener('click', () => {
      const id = b.dataset.id;
      if (comp.has(id)) { if (comp.size <= 1) return; comp.delete(id); }
      else comp.add(id);
      b.setAttribute('aria-pressed', String(comp.has(id)));
      carregar();
    }));
  }

  function preencherSelects() {
    const f = (D.filtros || {});
    const opts = (sel, vals, ph, atual) => {
      sel.innerHTML = '<option value="">' + ph + '</option>' + vals.map(v => `<option>${esc(v)}</option>`).join('');
      sel.value = vals.includes(atual) ? atual : '';
    };
    opts($('evoDir'), f.diretorias || [], 'Todas as diretorias', filtro.dir);
    opts($('evoGer'), f.gerencias || [], 'Todas as gerências', filtro.ger);
    opts($('evoSup'), f.supervisoes || [], 'Todas as supervisões', filtro.sup);
  }

  function render() {
    const k = D.kpis || {};
    $('evk1').textContent = BRL.format(k.valor || 0);
    $('evk2').textContent = BRL.format(k.custoDsr || 0);
    $('evk3').textContent = fmtHM(k.horas || 0);
    $('evk4').textContent = INTL_NUM.format(k.colaboradores || 0);

    const nomes = (D.selecionadas || []).join(' · ');
    const recorte = [filtro.dir, filtro.ger, filtro.sup].filter(Boolean).join(' › ');
    $('evoResumo').innerHTML = '<b>' + esc(nomes) + '</b>' + (recorte ? ' · recorte: ' + esc(recorte) : ' · toda a área visível');

    desenhar();
    tabela();
  }

  function base(extra) {
    const t = tema();
    return Object.assign({
      color: [t.teal, t.amber, '#3DBFA0', '#8A6FB0', '#8AA6AD'],
      textStyle: { fontFamily: "Archivo, 'Segoe UI', system-ui, sans-serif", color: t.ink },
      grid: { left: 8, right: 12, top: 40, bottom: 8, containLabel: true },
      tooltip: { trigger: 'axis', valueFormatter: v => BRL.format(v || 0) },
      aria: { enabled: true },
    }, extra);
  }

  function chart(id) {
    const el = $(id);
    if (!el) return null;
    if (!charts[id]) charts[id] = echarts.init(el, null, { renderer: 'canvas' });
    return charts[id];
  }

  function desenhar() {
    if (typeof echarts === 'undefined') return;
    const t = tema();
    const meses = D.meses || [];

    // Evolução mensal: barras (valor) + linha (horas)
    chart('evcEvolucao').setOption(base({
      tooltip: { trigger: 'axis' },
      legend: { top: 0, data: ['Valor pago', 'Horas'] },
      xAxis: { type: 'category', data: meses.map(m => m.nome), axisLine: { lineStyle: { color: t.line } } },
      yAxis: [
        { type: 'value', name: 'R$', axisLabel: { formatter: v => (v / 1000).toLocaleString('pt-BR') + 'k' }, splitLine: { lineStyle: { color: t.line } } },
        { type: 'value', name: 'horas', axisLabel: { formatter: v => INTL_NUM.format(v) }, splitLine: { show: false } },
      ],
      series: [
        { name: 'Valor pago', type: 'bar', data: meses.map(m => m.valor), itemStyle: { color: t.teal, borderRadius: [4, 4, 0, 0] }, tooltip: { valueFormatter: v => BRL.format(v || 0) } },
        { name: 'Horas', type: 'line', yAxisIndex: 1, smooth: true, data: meses.map(m => m.horas), itemStyle: { color: t.amber }, tooltip: { valueFormatter: v => fmtHM(v || 0) } },
      ],
    }), true);

    // Composição do custo
    chart('evcComposicao').setOption(base({
      tooltip: { trigger: 'item', valueFormatter: v => BRL.format(v || 0) },
      legend: { bottom: 0 },
      series: [{
        type: 'pie', radius: ['45%', '70%'], center: ['50%', '45%'],
        data: (D.eventos || []).map(e => ({ name: NOMES[e.evento] || e.evento, value: e.valor, itemStyle: { color: CORES[e.evento] } })),
        label: { formatter: '{b}\n{d}%', color: t.ink },
      }],
    }), true);

    // Seções que mais pagaram
    const sec = (D.topSecoes || []).slice().reverse();
    chart('evcSecoes').setOption(base({
      tooltip: { trigger: 'axis', valueFormatter: v => BRL.format(v || 0) },
      grid: { left: 8, right: 60, top: 16, bottom: 8, containLabel: true },
      xAxis: { type: 'value', axisLabel: { formatter: v => (v / 1000).toLocaleString('pt-BR') + 'k' }, splitLine: { lineStyle: { color: t.line } } },
      yAxis: { type: 'category', data: sec.map(s => s.secao), axisLabel: { width: 180, overflow: 'truncate', color: t.ink } },
      series: [{ type: 'bar', data: sec.map(s => s.valor), itemStyle: { color: t.teal, borderRadius: [0, 4, 4, 0] }, label: { show: true, position: 'right', formatter: p => BRL0.format(p.value), color: t.ink3 } }],
    }), true);

    // Top 15 colaboradores
    const col = (D.topColaboradores || []).slice().reverse();
    chart('evcColabs').setOption(base({
      tooltip: { trigger: 'axis', valueFormatter: v => BRL.format(v || 0) },
      grid: { left: 8, right: 60, top: 16, bottom: 8, containLabel: true },
      xAxis: { type: 'value', axisLabel: { formatter: v => (v / 1000).toLocaleString('pt-BR') + 'k' }, splitLine: { lineStyle: { color: t.line } } },
      yAxis: { type: 'category', data: col.map(c => c.nome), axisLabel: { width: 180, overflow: 'truncate', color: t.ink } },
      series: [{ type: 'bar', data: col.map(c => c.valor), itemStyle: { color: t.amber, borderRadius: [0, 4, 4, 0] }, label: { show: true, position: 'right', formatter: p => BRL0.format(p.value), color: t.ink3 } }],
    }), true);

    // Evolução por diretoria (multi-linha)
    const dirs = D.porDiretoria || [];
    const paleta = [t.teal, t.amber, '#3DBFA0', '#8A6FB0', '#C2504B', '#4E7FB5', '#B58B3A'];
    chart('evcDir').setOption(base({
      tooltip: { trigger: 'axis' },
      legend: { top: 0, type: 'scroll' },
      xAxis: { type: 'category', data: meses.map(m => m.nome), axisLine: { lineStyle: { color: t.line } } },
      yAxis: { type: 'value', axisLabel: { formatter: v => (v / 1000).toLocaleString('pt-BR') + 'k' }, splitLine: { lineStyle: { color: t.line } } },
      series: dirs.map((d, i) => ({
        name: d.diretoria, type: 'line', smooth: true,
        data: (d.meses || []).map(m => m.valor),
        itemStyle: { color: paleta[i % paleta.length] },
      })),
    }), true);
  }

  function tabela() {
    const lista = D.colaboradores || [];
    const termo = q.trim().toLowerCase();
    const filtrada = termo
      ? lista.filter(c => (c.nome + ' ' + c.chapa + ' ' + c.secao + ' ' + c.diretoria).toLowerCase().includes(termo))
      : lista;
    const rank = new Map();
    lista.forEach((c, i) => rank.set(c.chapa + c.nome, i + 1));
    $('evoTb').innerHTML = filtrada.slice(0, 100).map(c => `<tr class="static">
      <td class="num"><span class="pos">${rank.get(c.chapa + c.nome)}º</span></td>
      <td><strong>${esc(c.nome)}</strong><br><span class="cell-sub">Chapa ${esc(c.chapa)} · ${esc(c.funcao)}</span></td>
      <td>${esc(c.secao)}</td><td>${esc(c.diretoria)}</td>
      <td class="num mono">${fmtHM(c.horas)}</td>
      <td class="num mono"><strong>${BRL.format(c.valor)}</strong></td>
    </tr>`).join('') || '<tr><td colspan="6" class="empty">Nenhum colaborador encontrado.</td></tr>';
    $('evoTcount').textContent = INTL_NUM.format(filtrada.length) + ' colaboradores' + (filtrada.length > 100 ? ' (exibindo 100)' : '');
  }

  // Número (inclusive negativo, com separador pt-BR) não é fórmula: sem prefixo.
  // Demais células iniciadas por = + - @ TAB ou CR viram texto com prefixo '.
  const NUMERO_CSV = /^-?\d+([.,]\d+)*$/;
  const seguroCsv = v => {
    if (typeof v === 'number') return String(v);
    const s = String(v ?? '');
    if (NUMERO_CSV.test(s)) return s;
    return /^[=+\-@\t\r]/.test(s) ? "'" + s : s;
  };

  function csv() {
    if (!D) return;
    const cab = ['Chapa', 'Nome', 'Funcao', 'Secao', 'Diretoria', 'Horas', 'Valor'];
    const linhas = (D.colaboradores || []).map(c => [c.chapa, c.nome, c.funcao, c.secao, c.diretoria, String(c.horas).replace('.', ','), String(c.valor).replace('.', ',')]);
    const txt = '﻿' + [cab, ...linhas].map(l => l.map(x => '"' + seguroCsv(x).replace(/"/g, '""') + '"').join(';')).join('\r\n');
    const nome = 'evolucao-mensal-' + (D.selecionadas || []).join('_').replace(/\//g, '-') + '.csv';
    const a = document.createElement('a');
    a.href = URL.createObjectURL(new Blob([txt], { type: 'text/csv;charset=utf-8' }));
    a.download = nome;
    a.click();
    URL.revokeObjectURL(a.href);
  }

  // Filtros
  $('evoDir').addEventListener('change', e => { filtro.dir = e.target.value; filtro.ger = filtro.sup = ''; carregar(); });
  $('evoGer').addEventListener('change', e => { filtro.ger = e.target.value; filtro.sup = ''; carregar(); });
  $('evoSup').addEventListener('change', e => { filtro.sup = e.target.value; carregar(); });
  $('evoClear').addEventListener('click', () => {
    filtro = { dir: '', ger: '', sup: '' };
    if (D) comp = new Set(D.competencias.map(c => String(c.Id ?? c.id)));
    q = ''; $('evoQ').value = '';
    carregar();
  });
  $('evoCsv').addEventListener('click', csv);
  $('evoQ').addEventListener('input', e => { q = e.target.value; tabela(); });

  let redimensionar = null;
  window.addEventListener('resize', () => {
    clearTimeout(redimensionar);
    redimensionar = setTimeout(() => Object.values(charts).forEach(c => c.resize()), 150);
  });

  window.EVO = {
    abrir() {
      if (!D) carregar();
      else Object.values(charts).forEach(c => c.resize());
    },
  };
})();
