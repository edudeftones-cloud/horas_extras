let token = null;
async function getToken() {
  if (token) return token;
  const r = await fetch('/api/antiforgery', { credentials: 'same-origin' });
  token = (await r.json()).requestToken;
  return token;
}
async function api(url, opt = {}) {
  const r = await fetch(url, { credentials: 'same-origin', headers: { 'X-XSRF-TOKEN': await getToken(), ...(opt.headers || {}) }, ...opt });
  if (r.status === 401) { location.href = 'login.html'; throw new Error('401'); }
  if (r.status === 403) { location.href = 'sem-acesso.html'; throw new Error('403'); }
  if (!r.ok) throw new Error(r.status);
  return r.json();
}

const REDUZ_MOVIMENTO = matchMedia('(prefers-reduced-motion: reduce)').matches;
const rolarTopo = () => window.scrollTo({ top: 0, behavior: REDUZ_MOVIMENTO ? 'auto' : 'smooth' });

let ultimaAcao = 0;
async function beacon(tipo, extra = {}) {
  const agora = Date.now();
  if (agora - ultimaAcao < 5000) return;
  ultimaAcao = agora;
  try {
    await fetch('/api/audit', {
      method: 'POST',
      credentials: 'same-origin',
      keepalive: true,
      headers: { 'X-XSRF-TOKEN': await getToken(), 'Content-Type': 'application/json' },
      body: JSON.stringify({ tipo, ...extra })
    });
  } catch (e) {}
}
setInterval(() => { if (document.visibilityState === 'visible') beacon('heartbeat'); }, 60000);
addEventListener('pagehide', () => beacon('heartbeat'));

const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

const INTL_NUM = new Intl.NumberFormat('pt-BR');
const INTL_DOW = new Intl.DateTimeFormat('pt-BR', { weekday: 'long' });
const pad2 = n => String(n).padStart(2, '0');
const isoParaData = iso => { const p = String(iso || '').split('-'); return p.length === 3 ? new Date(+p[0], +p[1] - 1, +p[2]) : null; };
const fmtDataBR = d => d ? pad2(d.getDate()) + '/' + pad2(d.getMonth() + 1) + '/' + d.getFullYear() : '';
const fmtDiaMes = d => pad2(d.getDate()) + '/' + pad2(d.getMonth() + 1);

function pintarIdentidade(me) {
  const nome = esc(me.displayName || me.sam || '');
  const rotulo = me.papel === 'auditor' ? 'Auditoria' : esc(me.area || '');
  let h = nome ? '<span class="who">' + nome + '</span>' : '';
  if (rotulo) h += '<span class="role">' + rotulo + '</span>';
  if (me.papel === 'auditor') {
    h += '<a href="admin/import.html">Administração</a>';
  }
  if (me.papel === 'auditor' || me.papel === 'gestor') {
    const tp4 = $('tab-p4');
    if (tp4) tp4.hidden = false;
    const tp5 = $('tab-p5');
    if (tp5) tp5.hidden = false;
  }
  h += '<button type="button" id="sair">Sair</button>';
  $('me').innerHTML = h;
  $('sair').addEventListener('click', async () => {
    try {
      await fetch('/api/logout', { method: 'POST', credentials: 'same-origin', headers: { 'X-XSRF-TOKEN': await getToken() } });
    } catch (e) {}
    location.href = 'login.html';
  });
}

function pintarCompetencia(c) {
  if (!c) return;
  const nome = c.nome || '';
  const comp = $('hd-comp');
  if (comp && nome) comp.textContent = nome;
  if (nome) document.title = 'Horas Extras · Painel Executivo · ' + nome;
  const periodo = $('hd-period');
  if (periodo) periodo.textContent = 'Período de apuração: ' + fmtDataBR(isoParaData(c.periodoInicio)) + ' a ' + fmtDataBR(isoParaData(c.periodoFim));
}

let DATA = null;
let C = [];
let R = [];
let COMPETENCIAS = [];
let compSel = null;

async function carregarDados(id) {
  const dados = await api(id ? '/api/dados?competenciaId=' + encodeURIComponent(id) : '/api/dados');
  if (!dados) return;
  DATA = dados;
  C = DATA.collabs || [];
  R = DATA.rows || [];
  PAPEIS = null;
  pintarCompetencia(DATA.competencia);
  render();
}

function preencherCompetencias() {
  const sel = $('fComp');
  if (!sel) return;
  if (!COMPETENCIAS.length) { sel.innerHTML = ''; sel.disabled = true; return; }
  const ativa = COMPETENCIAS.find(c => c.ativa) || COMPETENCIAS[0];
  if (!COMPETENCIAS.some(c => String(c.id) === String(compSel))) compSel = String(ativa.id);
  sel.innerHTML = COMPETENCIAS.map(c =>
    `<option value="${esc(c.id)}"${String(c.id) === String(compSel) ? ' selected' : ''}>${esc(c.nome)}${c.ativa ? ' (ativa)' : ''}</option>`
  ).join('');
}

async function init() {
  const me = await api('/api/me');
  pintarIdentidade(me);
  if (me.papel === 'semVinculo') { location.href = 'sem-acesso.html'; return; }
  try { COMPETENCIAS = await api('/api/painel/competencias'); } catch (e) { COMPETENCIAS = []; }
  lerUrl();
  preencherCompetencias();
  await carregarDados(compSel);
  if (diaAtual) abrirDia(diaAtual);
}

const WK = new Set(['Sábado', 'Domingo']);
const $ = id => document.getElementById(id);
const fmtHM = m => { m = Math.round(m); return Math.floor(m / 60).toLocaleString('pt-BR') + 'h' + String(m % 60).padStart(2, '0'); };
const fmtColon = m => { m = Math.round(m); return pad2(Math.floor(m / 60)) + ':' + pad2(m % 60); };
const fmtH = m => (m / 60).toLocaleString('pt-BR', { minimumFractionDigits: 1, maximumFractionDigits: 1 });

let F = { d: '', g: '', s: '', c: '' };
let diaAtual = '';
let diaCritico = '';
let detAberto = false;
let aba = 'p1';

function options(sel, vals, placeholder) {
  const cur = sel.value;
  sel.innerHTML = '<option value="">' + placeholder + '</option>' + vals.map(v => `<option>${esc(v)}</option>`).join('');
  if (vals.includes(cur)) sel.value = cur;
}
function cascade() {
  let pool = C;
  options($('fDir'), [...new Set(C.map(x => x[4]))].sort(), 'Todas as diretorias');
  $('fDir').value = F.d;
  if (F.d) pool = pool.filter(x => x[4] === F.d);
  options($('fGer'), [...new Set(pool.map(x => x[3]))].sort(), 'Todas as gerências');
  $('fGer').value = F.g = (pool.some(x => x[3] === F.g) ? F.g : '');
  if (F.g) pool = pool.filter(x => x[3] === F.g);
  options($('fSup'), [...new Set(pool.map(x => x[2]))].sort(), 'Todas as supervisões');
  $('fSup').value = F.s = (pool.some(x => x[2] === F.s) ? F.s : '');
  if (F.s) pool = pool.filter(x => x[2] === F.s);
  options($('fCol'), [...new Set(pool.map(x => x[1]))].sort(), 'Todos os colaboradores');
  $('fCol').value = F.c = (pool.some(x => x[1] === F.c) ? F.c : '');
}
function filteredRows() {
  return R.filter(r => {
    const c = C[r[0]];
    return (!F.d || c[4] === F.d) && (!F.g || c[3] === F.g) && (!F.s || c[2] === F.s) && (!F.c || c[1] === F.c);
  });
}
function groupSum(rows, keyFn) {
  const m = new Map();
  rows.forEach(r => { const k = keyFn(C[r[0]]); m.set(k, (m.get(k) || 0) + r[3]); });
  return [...m.entries()].sort((a, b) => b[1] - a[1]);
}

/* Nível mais alto de cada pessoa (diretor > gerente > supervisor), como no rótulo da área.
   Evita que um diretor apareça também no ranking das gerências (e assim por diante). */
let PAPEIS = null;
function papeis() {
  if (PAPEIS) return PAPEIS;
  const dirs = new Set(), gers = new Set(), sups = new Set();
  C.forEach(c => { if (c[4]) dirs.add(c[4]); if (c[3]) gers.add(c[3]); if (c[2]) sups.add(c[2]); });
  PAPEIS = { dirs, gers, sups };
  return PAPEIS;
}
function papelDe(nome) {
  const p = papeis();
  if (p.dirs.has(nome)) return 'diretor';
  if (p.gers.has(nome)) return 'gerente';
  if (p.sups.has(nome)) return 'supervisor';
  return '';
}
const NIVEIS = { dir: { idx: 4, papel: 'diretor' }, ger: { idx: 3, papel: 'gerente' }, sup: { idx: 2, papel: 'supervisor' } };
function grupoNivel(rows, nivel) {
  const { idx, papel } = NIVEIS[nivel];
  const m = new Map();
  rows.forEach(r => {
    const nome = C[r[0]][idx];
    if (!nome || papelDe(nome) !== papel) return;
    m.set(nome, (m.get(nome) || 0) + r[3]);
  });
  return [...m.entries()].sort((a, b) => b[1] - a[1]);
}
function bars(el, arr, total, { limit = 10, onClick = null, hotPct = 0 } = {}) {
  el.innerHTML = '';
  if (!arr.length) { el.innerHTML = '<div class="empty">Sem dados para o recorte selecionado.</div>'; return; }
  const max = arr[0][1];
  arr.slice(0, limit).forEach(([k, v]) => {
    const b = document.createElement(onClick ? 'button' : 'div');
    if (onClick) b.type = 'button';
    b.className = 'brow' + (onClick ? '' : ' static') + ((hotPct && v / total >= hotPct) ? ' hot' : '');
    const nm = document.createElement('span');
    nm.className = 'nm';
    nm.title = k;
    nm.textContent = k;
    const tk = document.createElement('span');
    tk.className = 'tk';
    const i = document.createElement('i');
    i.style.width = (v / max * 100).toFixed(1) + '%';   // CSSOM (CSP permite; style inline não)
    tk.appendChild(i);
    const hv = document.createElement('span');
    hv.className = 'hv mono';
    hv.textContent = fmtHM(v);
    b.append(nm, tk, hv);
    if (onClick) b.addEventListener('click', () => onClick(k));
    el.appendChild(b);
  });
}

/* ---------- régua de competência ---------- */
function diasDoPeriodo() {
  const comp = DATA && DATA.competencia;
  if (!comp) return [];
  const ini = isoParaData(comp.periodoInicio), fim = isoParaData(comp.periodoFim);
  if (!ini || !fim) return [];
  const out = [];
  for (let d = new Date(ini); d <= fim; d.setDate(d.getDate() + 1)) out.push({ key: fmtDiaMes(d), date: new Date(d) });
  return out;
}

/* ---------- painel do dia ---------- */
function abrirDia(key) {
  const dias = diasDoPeriodo();
  if (!dias.some(x => x.key === key)) return;
  diaAtual = key;
  renderDia();
  const dlg = $('diaDlg');
  if (!dlg.open) dlg.showModal();
  beacon('view', { recorte: 'dia=' + key });
  syncUrl();
}

function fecharDia() {
  const dlg = $('diaDlg');
  if (dlg.open) dlg.close();
}

function moverDia(passo) {
  const dias = diasDoPeriodo();
  const i = dias.findIndex(x => x.key === diaAtual);
  const j = i + passo;
  if (i < 0 || j < 0 || j >= dias.length) return;
  diaAtual = dias[j].key;
  renderDia();
  beacon('view', { recorte: 'dia=' + diaAtual });
  syncUrl();
}

function renderDia() {
  const dias = diasDoPeriodo();
  const idx = dias.findIndex(x => x.key === diaAtual);
  const info = dias[idx];
  if (!info) return;

  const todas = filteredRows();
  const rows = todas.filter(r => r[1] === diaAtual);
  const total = rows.reduce((a, r) => a + r[3], 0);
  const nCol = new Set(rows.map(r => r[0])).size;
  const totalPeriodo = todas.reduce((a, r) => a + r[3], 0);
  const nDias = new Set(todas.map(r => r[1])).size || 1;
  const mediaDia = totalPeriodo / nDias;
  const pct = totalPeriodo ? total / totalPeriodo : 0;

  const dow = INTL_DOW.format(info.date);
  const wk = info.date.getDay() === 0 || info.date.getDay() === 6;
  $('diaTitulo').textContent = info.key + '/' + info.date.getFullYear();
  $('diaDow').textContent = (wk ? 'Fim de semana · ' : '') + dow.charAt(0).toUpperCase() + dow.slice(1);
  $('diaPrev').disabled = idx <= 0;
  $('diaNext').disabled = idx >= dias.length - 1;

  $('dk1').textContent = fmtHM(total);
  $('dk2').textContent = INTL_NUM.format(nCol);
  $('dk3').textContent = nCol ? fmtH(total / nCol) + 'h' : '—';
  $('dk4').textContent = (pct * 100).toLocaleString('pt-BR', { maximumFractionDigits: 1 }) + '%';

  if (nCol) {
    const delta = mediaDia ? (total - mediaDia) / mediaDia : 0;
    const sinal = delta >= 0 ? '+' : '−';
    $('diaCmp').textContent = `${sinal}${Math.abs(delta * 100).toLocaleString('pt-BR', { maximumFractionDigits: 0 })}% vs. média dos dias com HE (${fmtHM(mediaDia)})`;
  } else {
    $('diaCmp').textContent = 'Sem horas extras neste dia.';
  }

  bars($('diaSup'), grupoNivel(rows, 'sup'), total, { limit: 8 });
  bars($('diaGer'), grupoNivel(rows, 'ger'), total, { limit: 8 });

  const lista = rows.map(r => { const c = C[r[0]]; return { nome: c[1], chapa: c[0], sup: c[2], ger: c[3], m: r[3] }; })
    .sort((a, b) => b.m - a.m);
  $('diaTb').innerHTML = lista.map((x, i) => `<tr class="row-click" data-c="${esc(x.nome)}">
    <td class="num"><span class="pos">${i + 1}º</span></td>
    <td><strong>${esc(x.nome)}</strong><br><span class="cell-sub">Chapa ${esc(x.chapa)}</span></td>
    <td>${esc(x.sup)}</td><td>${esc(x.ger)}</td>
    <td class="num mono"><strong>${fmtHM(x.m)}</strong></td>
  </tr>`).join('') || '<tr><td colspan="5" class="empty">Sem horas extras neste dia.</td></tr>';
}

function buildRegua(rows) {
  const el = $('regua');
  el.innerHTML = '';
  const dias = diasDoPeriodo();
  if (!dias.length) return;
  const byDay = new Map();
  rows.forEach(r => byDay.set(r[1], (byDay.get(r[1]) || 0) + r[3]));
  const max = Math.max(...dias.map(x => byDay.get(x.key) || 0), 1);
  let mesAnterior = null;
  dias.forEach(({ key, date: dt }) => {
    const v = byDay.get(key) || 0;
    const dow = dt.getDay();
    const wk = dow === 0 || dow === 6;
    // Vira mês (ex.: período 20/08 a 07/09): sem isto o rótulo pula de "31" pra "01" sem
    // aviso, parecendo um dia voltando no tempo. Marca o 1º dia de cada mês com "D/M".
    const viraMes = dt.getMonth() !== mesAnterior;
    mesAnterior = dt.getMonth();
    const col = document.createElement('div');
    col.className = 'dia-col' + (viraMes ? ' mes-novo' : '');
    const lbl = document.createElement('span');
    lbl.className = 'dia-lbl' + (wk ? ' wk' : '');
    lbl.textContent = viraMes ? (dt.getDate() + '/' + (dt.getMonth() + 1)) : pad2(dt.getDate());
    const b = document.createElement('button');
    b.type = 'button';
    b.className = 'dia' + (wk ? ' wk' : '');
    b.style.setProperty('--i', (v / max).toFixed(3));
    const colabs = new Set(rows.filter(r => r[1] === key).map(r => r[0])).size;
    b.setAttribute('aria-label', `${key}, ${INTL_DOW.format(dt)}, ${fmtHM(v)}, ${INTL_NUM.format(colabs)} colaborador(es)`);
    b.title = `${key} · ${INTL_DOW.format(dt)} · ${fmtHM(v)}`;
    b.setAttribute('aria-pressed', String(key === diaAtual));
    b.addEventListener('click', () => abrirDia(key));
    col.append(lbl, b);
    el.appendChild(col);
  });
  if (!diaAtual) $('reguaCap').textContent = 'Clique em um dia para abrir o painel do dia.';
}

function render() {
  cascade();
  const rows = filteredRows();
  const total = rows.reduce((a, r) => a + r[3], 0);
  const nCol = new Set(rows.map(r => r[0])).size;

  $('hd-total').textContent = fmtHM(total) + ' acumuladas';
  $('k1').textContent = fmtHM(total);
  $('k1s').textContent = INTL_NUM.format(rows.length) + ' lançamentos no período';
  $('k2').textContent = INTL_NUM.format(nCol);
  $('k2s').textContent = F.d || F.g || F.s || F.c ? 'no recorte filtrado' : 'em toda a instituição';
  $('k3').textContent = nCol ? fmtH(total / nCol) + 'h' : '—';

  const dayMap = new Map();
  rows.forEach(r => dayMap.set(r[1], (dayMap.get(r[1]) || 0) + r[3]));
  const days = [...dayMap.entries()].sort((a, b) => {
    const [da, ma] = a[0].split('/'), [db, mb] = b[0].split('/');
    return (ma + da).localeCompare(mb + db);
  });
  if (days.length) {
    const top = [...days].sort((a, b) => b[1] - a[1])[0];
    diaCritico = top[0];
    $('k4').textContent = top[0];
    $('k4s').textContent = fmtHM(top[1]) + ' concentradas neste dia';
  } else { diaCritico = ''; $('k4').textContent = '—'; $('k4s').textContent = ''; }

  buildRegua(rows);

  // página 1
  bars($('rkDir'), grupoNivel(rows, 'dir'), total, { limit: 6, onClick: k => { F.d = k; F.g = F.s = F.c = ''; render(); go('p2'); } });
  bars($('rkGer'), grupoNivel(rows, 'ger'), total, { limit: 12, hotPct: .15, onClick: k => { F.g = k; F.s = F.c = ''; const d = C.find(c => c[3] === k); if (d) F.d = d[4]; render(); go('p2'); } });
  bars($('rkSup'), grupoNivel(rows, 'sup'), total, { limit: 10, onClick: k => { F.s = k; F.c = ''; const d = C.find(c => c[2] === k && (!F.g || c[3] === F.g)); if (d) { F.g = d[3]; F.d = d[4]; } render(); go('p2'); } });
  bars($('rkCol'), groupSum(rows, c => c[1]), total, { limit: 10, onClick: k => { F.c = k; render(); go('p3'); } });

  // página 2
  $('t2g').textContent = F.d ? 'Gerências — ' + F.d.split(' ')[0] + ' ' + (F.d.split(' ')[1] || '') : 'Gerências (todas as diretorias)';
  $('t2s').textContent = F.g ? 'Supervisões — ' + F.g : 'Supervisões do recorte';
  bars($('d2Ger'), grupoNivel(rows, 'ger'), total, { limit: 12, hotPct: .15, onClick: k => { F.g = k; F.s = F.c = ''; const d = C.find(c => c[3] === k); if (d) F.d = d[4]; render(); } });
  bars($('d2Sup'), grupoNivel(rows, 'sup'), total, { limit: 12, onClick: k => { F.s = k; F.c = ''; render(); } });
  $('t2c').textContent = (F.s ? 'Supervisão ' + F.s + ' · ' : '') + 'Top 15 por horas extras';
  bars($('d2Col'), groupSum(rows, c => c[1]), total, { limit: 15, onClick: k => { F.c = k; render(); go('p3'); } });

  // página 3
  buildTable(rows, total);
  buildDetail(rows);
  $('crumb').innerHTML = (F.d || F.g || F.s || F.c)
    ? 'Recorte ativo: ' + ['Diretoria <b>' + esc(F.d) + '</b>', 'Gerência <b>' + esc(F.g) + '</b>', 'Supervisão <b>' + esc(F.s) + '</b>', 'Colaborador <b>' + esc(F.c) + '</b>'].filter((x, i) => [F.d, F.g, F.s, F.c][i]).join(' › ')
    : 'Exibindo todos os dados da instituição. Use os filtros ou clique nas barras para detalhar.';
  syncUrl();
  if (diaAtual && $('diaDlg').open) renderDia();
}

/* ---------- tabela ---------- */
let sortK = 'm', sortAsc = false, pg = 0; const PER = 25;
function buildTable(rows, total) {
  const agg = groupSum(rows, c => c.join('|'));
  let list = agg.map(([k, v]) => { const [chapa, n, s, g, d] = k.split('|'); return { chapa, n, s, g, d, m: v, pct: total ? v / total : 0 }; });
  const q = $('q').value.trim().toLowerCase();
  if (q) list = list.filter(x => (x.n + ' ' + x.chapa + ' ' + x.g + ' ' + x.s + ' ' + x.d).toLowerCase().includes(q));
  list.sort((a, b) => { const A = a[sortK], B = b[sortK]; return (typeof A === 'string' ? A.localeCompare(B) : A - B) * (sortAsc ? 1 : -1); });
  const rank = new Map(); [...list].sort((a, b) => b.m - a.m).forEach((x, i) => rank.set(x.chapa + x.n, i + 1));
  const pages = Math.max(1, Math.ceil(list.length / PER)); pg = Math.min(pg, pages - 1);
  const slice = list.slice(pg * PER, pg * PER + PER);
  $('tb').innerHTML = slice.map(x => `<tr class="row-click" data-c="${esc(x.n)}">
    <td class="num"><span class="pos">${rank.get(x.chapa + x.n)}º</span></td>
    <td><strong>${esc(x.n)}</strong><br><span class="cell-sub">Chapa ${esc(x.chapa)}</span></td>
    <td>${esc(x.d)}</td><td>${esc(x.g)}</td><td>${esc(x.s)}</td>
    <td class="num mono"><strong>${fmtHM(x.m)}</strong></td>
    <td class="num">${x.pct >= 0.01 ? '<span class="pill">' + (x.pct * 100).toFixed(1).replace('.', ',') + '%</span>' : (x.pct * 100).toFixed(2).replace('.', ',') + '%'}</td>
  </tr>`).join('') || '<tr><td colspan="7" class="empty">Nenhum colaborador encontrado para a busca.</td></tr>';
  $('tcount').textContent = INTL_NUM.format(list.length) + ' colaboradores';
  $('pinfo').textContent = 'Página ' + (pg + 1) + ' de ' + pages;
  $('prev').disabled = pg === 0; $('next').disabled = pg >= pages - 1;
  document.querySelectorAll('th[data-k]').forEach(th => {
    const k = th.dataset.k;
    th.setAttribute('aria-sort', k === sortK ? (sortAsc ? 'ascending' : 'descending') : 'none');
  });
}
/* ---------- detalhamento por data (por colaborador) ---------- */
function buildDetail(rows) {
  const card = $('detCard');
  if (!F.c) { card.classList.add('hidden'); detAberto = false; return; }
  card.classList.remove('hidden');
  if (!detAberto) { detAberto = true; beacon('view', { recorte: F.c }); }
  const list = rows.slice().sort((a, b) => {
    const [da, ma] = a[1].split('/'), [db, mb] = b[1].split('/');
    return (ma + da).localeCompare(mb + db);
  });
  const total = list.reduce((s, r) => s + r[3], 0);
  const c = C.find(x => x[1] === F.c);
  const ano = (DATA && DATA.competencia && String(DATA.competencia.periodoInicio).slice(0, 4)) || '2026';
  $('detTitle').textContent = 'Detalhamento por data — ' + F.c;
  $('detHint').innerHTML = c
    ? 'Chapa ' + esc(c[0]) + ' · Supervisão <b>' + esc(c[2]) + '</b> · Gerência <b>' + esc(c[3]) + '</b> · Diretoria <b>' + esc(c[4]) + '</b>'
    : 'Datas em que o colaborador realizou horas extras';
  $('detBody').innerHTML = list.map((r, i) => `<tr class="static">
    <td class="num"><span class="pos">${i + 1}º</span></td>
    <td class="mono">${esc(r[1])}/${esc(ano)}</td>
    <td>${esc(r[2])}${WK.has(r[2]) ? ' <span class="pill">Fim de semana</span>' : ''}</td>
    <td class="num mono">${fmtColon(r[3])}</td>
    <td class="num mono"><strong>${fmtHM(r[3])}</strong></td>
  </tr>`).join('') || '<tr><td colspan="5" class="empty">Sem lançamentos de horas extras no recorte.</td></tr>';
  $('detFoot').innerHTML = '<b>' + INTL_NUM.format(list.length) + '</b> dia(s) com horas extras · total acumulado <b>' + fmtHM(total) + '</b>';
}

document.querySelectorAll('th[data-k] button').forEach(btn => btn.addEventListener('click', () => {
  const th = btn.closest('th'); const k = th.dataset.k; if (k === 'rk') return;
  if (sortK === k) sortAsc = !sortAsc; else { sortK = k; sortAsc = (k !== 'm' && k !== 'pct'); }
  pg = 0; render();
}));
$('tb').addEventListener('click', e => {
  const tr = e.target.closest('tr[data-c]');
  if (!tr) return;
  F.c = tr.dataset.c;
  const c = C.find(x => x[1] === F.c);
  if (c) { F.s = c[2]; F.g = c[3]; F.d = c[4]; }
  pg = 0; render();
  rolarTopo();
});
$('q').addEventListener('input', () => { pg = 0; render(); });
$('prev').addEventListener('click', () => { pg--; render(); });
$('next').addEventListener('click', () => { pg++; render(); });

/* ---------- painel do dia: interações ---------- */
$('diaPrev').addEventListener('click', () => moverDia(-1));
$('diaNext').addEventListener('click', () => moverDia(1));
$('diaFechar').addEventListener('click', fecharDia);
$('diaDlg').addEventListener('click', e => { if (e.target === $('diaDlg')) fecharDia(); });
$('diaDlg').addEventListener('close', () => {
  diaAtual = '';
  document.querySelectorAll('#regua .dia').forEach(d => d.setAttribute('aria-pressed', 'false'));
  $('reguaCap').textContent = 'Clique em um dia para abrir o painel do dia.';
  syncUrl();
});
$('diaTb').addEventListener('click', e => {
  const tr = e.target.closest('tr[data-c]');
  if (!tr) return;
  F.c = tr.dataset.c;
  const c = C.find(x => x[1] === F.c);
  if (c) { F.s = c[2]; F.g = c[3]; F.d = c[4]; }
  fecharDia();
  pg = 0; render(); go('p3');
});
$('k4card').addEventListener('click', () => { if (diaCritico) abrirDia(diaCritico); });
$('k4card').addEventListener('keydown', e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); if (diaCritico) abrirDia(diaCritico); } });

/* ---------- navegação / filtros ---------- */
function go(id) {
  aba = id;
  beacon('tab', { pagina: id });
  document.querySelectorAll('nav button[data-pg]').forEach(b => {
    const on = b.dataset.pg === id;
    b.classList.toggle('on', on);
    b.setAttribute('aria-selected', String(on));
  });
  document.querySelectorAll('.page').forEach(p => p.classList.toggle('on', p.id === id));
  if (id === 'p4' && window.EVO) window.EVO.abrir();
  if (id === 'p5' && window.DIV) window.DIV.abrir();
  rolarTopo();
  syncUrl();
}
document.querySelectorAll('nav button[data-pg]').forEach(b => b.addEventListener('click', () => go(b.dataset.pg)));
$('fDir').addEventListener('change', e => { F.d = e.target.value; F.g = F.s = F.c = ''; beacon('filter'); render(); });
$('fComp').addEventListener('change', async e => {
  compSel = e.target.value;
  F = { d: '', g: '', s: '', c: '' };
  diaAtual = ''; detAberto = false; pg = 0;
  beacon('filter');
  await carregarDados(compSel);
  syncUrl();
});
$('fGer').addEventListener('change', e => { F.g = e.target.value; F.s = F.c = ''; if (F.g) { const d = C.find(c => c[3] === F.g); if (d) F.d = d[4]; } beacon('filter'); render(); });
$('fSup').addEventListener('change', e => { F.s = e.target.value; F.c = ''; beacon('filter'); render(); });
$('fCol').addEventListener('change', e => { F.c = e.target.value; beacon('filter'); render(); });
$('clear').addEventListener('click', () => { F = { d: '', g: '', s: '', c: '' }; $('q').value = ''; pg = 0; beacon('filter'); render(); });

/* ---------- estado na URL ---------- */
function syncUrl() {
  const u = new URLSearchParams();
  if (aba !== 'p1') u.set('aba', aba);
  if (F.d) u.set('dir', F.d);
  if (F.g) u.set('ger', F.g);
  if (F.s) u.set('sup', F.s);
  if (F.c) u.set('col', F.c);
  if (diaAtual) u.set('dia', diaAtual);
  if (compSel) u.set('comp', compSel);
  if (pg > 0) u.set('pg', pg + 1);
  const q = $('q').value.trim();
  if (q) u.set('q', q);
  const s = u.toString();
  history.replaceState(null, '', s ? '?' + s : location.pathname);
}
function lerUrl() {
  const u = new URLSearchParams(location.search);
  F.d = u.get('dir') || '';
  F.g = u.get('ger') || '';
  F.s = u.get('sup') || '';
  F.c = u.get('col') || '';
  diaAtual = u.get('dia') || '';
  compSel = u.get('comp') || null;
  const q = u.get('q') || '';
  if (q) $('q').value = q;
  const p = parseInt(u.get('pg') || '1', 10);
  pg = (Number.isFinite(p) && p > 0) ? p - 1 : 0;
  const a = u.get('aba');
  if (a === 'p2' || a === 'p3' || a === 'p4' || a === 'p5') aba = a;
  if (aba !== 'p1') go(aba);
}

init().catch(() => { });
