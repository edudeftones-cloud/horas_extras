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

function pintarIdentidade(me) {
  const nome = esc(me.displayName || me.sam || '');
  const rotulo = me.papel === 'auditor' ? 'Auditoria' : esc(me.area || '');
  let h = nome ? '<span style="font-weight:700">' + nome + '</span>' : '';
  if (rotulo) h += '<span style="opacity:.85">' + rotulo + '</span>';
  if (me.papel === 'auditor') {
    h += '<a href="admin/import.html" style="color:#9CC8D1;text-decoration:none;font-weight:600;border-bottom:1px dotted rgba(255,255,255,.45)">Administração</a>';
  }
  h += '<button type="button" id="sair" style="font:inherit;font-size:.74rem;font-weight:700;color:var(--teal-deep);background:#fff;border:none;border-radius:999px;padding:6px 14px;cursor:pointer">Sair</button>';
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
  const f = iso => { if (!iso) return ''; const p = String(iso).split('-'); return p.length === 3 ? p[2] + '/' + p[1] + '/' + p[0] : iso; };
  const nome = c.nome || '';
  const comp = $('hd-comp');
  if (comp && nome) comp.textContent = nome;
  if (nome) document.title = 'Horas Extras · Painel Executivo · ' + nome;
  const periodo = $('hd-period');
  if (periodo) periodo.textContent = 'Período de apuração: ' + f(c.periodoInicio) + ' a ' + f(c.periodoFim);
}

let DATA = null;
let C = [];
let R = [];

async function init() {
  const me = await api('/api/me');
  pintarIdentidade(me);
  if (me.papel === 'semVinculo') { location.href = 'sem-acesso.html'; return; }
  DATA = await api('/api/dados');
  if (!DATA) return;
  C = DATA.collabs || [];
  R = DATA.rows || [];
  pintarCompetencia(DATA.competencia);
  render();
}

const WK = new Set(['Sábado', 'Domingo']);

const $ = id => document.getElementById(id);
const fmtHM = m => { m = Math.round(m); return Math.floor(m / 60).toLocaleString('pt-BR') + 'h' + String(m % 60).padStart(2, '0'); };
const fmtColon = m => { m = Math.round(m); return String(Math.floor(m / 60)).padStart(2, '0') + ':' + String(m % 60).padStart(2, '0'); };
const fmtH = m => (m / 60).toLocaleString('pt-BR', { minimumFractionDigits: 1, maximumFractionDigits: 1 });

let F = { d: '', g: '', s: '', c: '' };
let detAberto = false;

function options(sel, vals, placeholder) {
  const cur = sel.value;
  sel.innerHTML = '<option value="">' + placeholder + '</option>' + vals.map(v => `<option>${v}</option>`).join('');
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
function bars(el, arr, total, { limit = 10, onClick = null, hotPct = 0 } = {}) {
  el.innerHTML = '';
  if (!arr.length) { el.innerHTML = '<div class="empty">Sem dados para o recorte selecionado.</div>'; return; }
  const max = arr[0][1];
  arr.slice(0, limit).forEach(([k, v]) => {
    const b = document.createElement(onClick ? 'button' : 'div');
    b.className = 'brow' + (onClick ? '' : ' static') + ((hotPct && v / total >= hotPct) ? ' hot' : '');
    b.innerHTML = `<span class="nm" title="${k}">${k}</span><span class="tk"><i style="width:${(v / max * 100).toFixed(1)}%"></i></span><span class="hv mono">${fmtHM(v)}</span>`;
    if (onClick) b.addEventListener('click', () => onClick(k));
    el.appendChild(b);
  });
}

function render() {
  cascade();
  const rows = filteredRows();
  const total = rows.reduce((a, r) => a + r[3], 0);
  const nCol = new Set(rows.map(r => r[0])).size;

  $('hd-total').textContent = fmtHM(total) + ' acumuladas';
  $('k1').textContent = fmtHM(total);
  $('k1s').textContent = rows.length.toLocaleString('pt-BR') + ' lançamentos no período';
  $('k2').textContent = nCol.toLocaleString('pt-BR');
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
    $('k4').textContent = top[0];
    $('k4s').textContent = fmtHM(top[1]) + ' concentradas neste dia';
  } else { $('k4').textContent = '—'; $('k4s').textContent = ''; }

  // página 1
  bars($('rkDir'), groupSum(rows, c => c[4]), total, { limit: 6, onClick: k => { F.d = k; F.g = F.s = F.c = ''; render(); go('p2'); } });
  bars($('rkGer'), groupSum(rows, c => c[3]), total, { limit: 12, hotPct: .15, onClick: k => { F.g = k; F.s = F.c = ''; const d = C.find(c => c[3] === k); if (d) F.d = d[4]; render(); go('p2'); } });
  bars($('rkSup'), groupSum(rows, c => c[2]), total, { limit: 10, onClick: k => { F.s = k; F.c = ''; const d = C.find(c => c[2] === k && (!F.g || c[3] === F.g)); if (d) { F.g = d[3]; F.d = d[4]; } render(); go('p2'); } });
  bars($('rkCol'), groupSum(rows, c => c[1]), total, { limit: 10, onClick: k => { F.c = k; render(); go('p3'); } });

  // trend
  const tr = $('trend'); tr.innerHTML = '';
  const tmax = Math.max(...days.map(d => d[1]), 1);
  days.forEach(([dt, v]) => {
    const wd = rows.find(r => r[1] === dt)?.[2] || '';
    const col = document.createElement('div'); col.className = 'tcol';
    col.innerHTML = `<span class="tv mono">${fmtH(v)}</span><div class="bar${WK.has(wd) ? ' wk' : ''}" style="height:${Math.max(2, v / tmax * 88)}%" title="${dt} · ${fmtHM(v)}"></div><span class="dt">${dt}</span>`;
    tr.appendChild(col);
  });

  // página 2
  $('t2g').textContent = F.d ? 'Gerências — ' + F.d.split(' ')[0] + ' ' + (F.d.split(' ')[1] || '') : 'Gerências (todas as diretorias)';
  $('t2s').textContent = F.g ? 'Supervisões — ' + F.g : 'Supervisões do recorte';
  bars($('d2Ger'), groupSum(rows, c => c[3]), total, { limit: 12, hotPct: .15, onClick: k => { F.g = k; F.s = F.c = ''; const d = C.find(c => c[3] === k); if (d) F.d = d[4]; render(); } });
  bars($('d2Sup'), groupSum(rows, c => c[2]), total, { limit: 12, onClick: k => { F.s = k; F.c = ''; render(); } });
  $('t2c').textContent = (F.s ? 'Supervisão ' + F.s + ' · ' : '') + 'Top 15 por horas extras';
  bars($('d2Col'), groupSum(rows, c => c[1]), total, { limit: 15, onClick: k => { F.c = k; render(); go('p3'); } });

  // página 3
  buildTable(rows, total);
  buildDetail(rows);
  $('crumb').innerHTML = (F.d || F.g || F.s || F.c)
    ? 'Recorte ativo: ' + ['Diretoria <b>' + F.d + '</b>', 'Gerência <b>' + F.g + '</b>', 'Supervisão <b>' + F.s + '</b>', 'Colaborador <b>' + F.c + '</b>'].filter((x, i) => [F.d, F.g, F.s, F.c][i]).join(' › ')
    : 'Exibindo todos os dados da instituição. Use os filtros ou clique nas barras para detalhar.';
}

/* ---- tabela ---- */
let sortK = 'm', sortAsc = false, pg = 0; const PER = 25;
function buildTable(rows, total) {
  const agg = groupSum(rows, c => c.join('|'));
  let list = agg.map(([k, v]) => { const [chapa, n, s, g, d] = k.split('|'); return { chapa, n, s, g, d, m: v, pct: total ? v / total : 0 }; });
  const q = $('q').value.trim().toLowerCase();
  if (q) list = list.filter(x => (x.n + ' ' + x.chapa + ' ' + x.g + ' ' + x.s + ' ' + x.d).toLowerCase().includes(q));
  list.sort((a, b) => { const A = a[sortK], B = b[sortK]; return (typeof A === 'string' ? A.localeCompare(B) : A - B) * (sortAsc ? 1 : -1); });
  // rank by hours desc regardless of sort
  const rank = new Map(); [...list].sort((a, b) => b.m - a.m).forEach((x, i) => rank.set(x.chapa + x.n, i + 1));
  const pages = Math.max(1, Math.ceil(list.length / PER)); pg = Math.min(pg, pages - 1);
  const slice = list.slice(pg * PER, pg * PER + PER);
  $('tb').innerHTML = slice.map(x => `<tr data-c="${x.n}" style="cursor:pointer">
    <td class="num"><span class="pos">${rank.get(x.chapa + x.n)}º</span></td>
    <td><strong>${x.n}</strong><br><span style="color:var(--ink-3);font-size:.7rem">Chapa ${x.chapa}</span></td>
    <td>${x.d}</td><td>${x.g}</td><td>${x.s}</td>
    <td class="num mono"><strong>${fmtHM(x.m)}</strong></td>
    <td class="num">${x.pct >= 0.01 ? '<span class="pill">' + (x.pct * 100).toFixed(1).replace('.', ',') + '%</span>' : (x.pct * 100).toFixed(2).replace('.', ',') + '%'}</td>
  </tr>`).join('') || '<tr><td colspan="7" class="empty">Nenhum colaborador encontrado para a busca.</td></tr>';
  $('tcount').textContent = list.length.toLocaleString('pt-BR') + ' colaboradores';
  $('pinfo').textContent = 'Página ' + (pg + 1) + ' de ' + pages;
  $('prev').disabled = pg === 0; $('next').disabled = pg >= pages - 1;
}
/* ---- detalhamento por data (por colaborador) ---- */
function buildDetail(rows) {
  const card = $('detCard');
  if (!F.c) { card.style.display = 'none'; detAberto = false; return; }
  card.style.display = '';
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
    ? 'Chapa ' + c[0] + ' · Supervisão <b>' + c[2] + '</b> · Gerência <b>' + c[3] + '</b> · Diretoria <b>' + c[4] + '</b>'
    : 'Datas em que o colaborador realizou horas extras';
  $('detBody').innerHTML = list.map((r, i) => `<tr class="static">
    <td class="num"><span class="pos">${i + 1}º</span></td>
    <td class="mono">${r[1]}/${ano}</td>
    <td>${r[2]}${WK.has(r[2]) ? ' <span class="pill">Fim de semana</span>' : ''}</td>
    <td class="num mono">${fmtColon(r[3])}</td>
    <td class="num mono"><strong>${fmtHM(r[3])}</strong></td>
  </tr>`).join('') || '<tr><td colspan="5" class="empty">Sem lançamentos de horas extras no recorte.</td></tr>';
  $('detFoot').innerHTML = '<b>' + list.length + '</b> dia(s) com horas extras · total acumulado <b>' + fmtHM(total) + '</b>';
}

document.querySelectorAll('th[data-k]').forEach(th => th.addEventListener('click', () => {
  const k = th.dataset.k; if (k === 'rk') return;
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
  window.scrollTo({ top: 0, behavior: 'smooth' });
});
$('q').addEventListener('input', () => { pg = 0; render(); });
$('prev').addEventListener('click', () => { pg--; render(); });
$('next').addEventListener('click', () => { pg++; render(); });

/* ---- navegação / filtros ---- */
function go(id) {
  beacon('tab', { pagina: id });
  document.querySelectorAll('nav button').forEach(b => b.classList.toggle('on', b.dataset.pg === id));
  document.querySelectorAll('.page').forEach(p => p.classList.toggle('on', p.id === id));
  window.scrollTo({ top: 0, behavior: 'smooth' });
}
document.querySelectorAll('nav button').forEach(b => b.addEventListener('click', () => go(b.dataset.pg)));
$('fDir').addEventListener('change', e => { F.d = e.target.value; F.g = F.s = F.c = ''; beacon('filter'); render(); });
$('fGer').addEventListener('change', e => { F.g = e.target.value; F.s = F.c = ''; if (F.g) { const d = C.find(c => c[3] === F.g); if (d) F.d = d[4]; } beacon('filter'); render(); });
$('fSup').addEventListener('change', e => { F.s = e.target.value; F.c = ''; beacon('filter'); render(); });
$('fCol').addEventListener('change', e => { F.c = e.target.value; beacon('filter'); render(); });
$('clear').addEventListener('click', () => { F = { d: '', g: '', s: '', c: '' }; $('q').value = ''; pg = 0; beacon('filter'); render(); });

init().catch(() => { });
