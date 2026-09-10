let token = null;
async function getToken() {
  if (token) return token;
  const r = await fetch('/api/antiforgery', { credentials: 'same-origin' });
  token = (await r.json()).requestToken;
  return token;
}

const $ = id => document.getElementById(id);
const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const json = r => r.json().catch(() => null);

class HttpError extends Error {
  constructor(status, body) {
    super('HTTP ' + status);
    this.status = status;
    this.body = body;
  }
}
const msgDe = (e) => {
  if (e instanceof HttpError && e.body && typeof e.body === 'object') {
    if (Array.isArray(e.body.erros) && e.body.erros.length) return e.body.erros[0];
    if (e.body.erro) return e.body.erro;
    if (e.body.motivo === 'semCompetencia') return 'Nenhuma competência cadastrada. Importe uma planilha primeiro.';
  }
  return '';
};

async function api(url, opt = {}) {
  const r = await fetch(url, { credentials: 'same-origin', ...opt, headers: { 'X-XSRF-TOKEN': await getToken(), ...(opt.headers || {}) } });
  if (r.status === 401) { location.href = '../login.html'; throw new HttpError(401, null); }
  if (r.status === 403) { location.href = '../sem-acesso.html'; throw new HttpError(403, null); }
  const body = r.status === 204 ? null : await json(r);
  if (!r.ok) throw new HttpError(r.status, body);
  return body;
}

const qs = (p) => {
  const u = new URLSearchParams();
  Object.entries(p || {}).forEach(([k, v]) => { if (v !== null && v !== undefined && v !== '') u.set(k, v); });
  const s = u.toString();
  return s ? '?' + s : '';
};

const param = (k) => new URLSearchParams(location.search).get(k);
function setParam(k, v) {
  const u = new URLSearchParams(location.search);
  if (v === null || v === undefined || v === '') u.delete(k); else u.set(k, v);
  const s = u.toString();
  history.replaceState(null, '', s ? '?' + s : location.pathname);
}

let _toastT = null;
function toast(msg, tipo = 'info') {
  let el = $('toast');
  if (!el) {
    el = document.createElement('div');
    el.id = 'toast';
    el.setAttribute('role', 'status');
    el.setAttribute('aria-live', 'polite');
    document.body.appendChild(el);
  }
  el.textContent = msg || '';
  el.className = 'toast ' + tipo + (msg ? ' show' : '');
  clearTimeout(_toastT);
  if (msg) _toastT = setTimeout(() => { el.className = 'toast ' + tipo; }, 5000);
}
function aviso(el, msg, tipo) {
  if (!el) return;
  el.hidden = !msg;
  el.textContent = msg || '';
  el.className = 'aviso ' + (tipo || '');
}

const fmtData = (iso) => {
  if (!iso) return '';
  const p = String(iso).split('-');
  return p.length === 3 ? p[2] + '/' + p[1] + '/' + p[0] : String(iso);
};
const fmtDataHora = (s) => {
  if (!s) return '';
  const d = new Date(s);
  if (isNaN(d)) return String(s);
  const p = n => String(n).padStart(2, '0');
  return p(d.getDate()) + '/' + p(d.getMonth() + 1) + '/' + d.getFullYear() + ' ' + p(d.getHours()) + ':' + p(d.getMinutes());
};
const fmtHM = m => {
  m = Math.round(m || 0);
  const sinal = m < 0 ? '-' : '';
  m = Math.abs(m);
  return sinal + Math.floor(m / 60).toLocaleString('pt-BR') + 'h' + String(m % 60).padStart(2, '0');
};

async function iniciar(pagina) {
  const me = await api('/api/me');
  if (!me || me.papel !== 'auditor') { location.href = '../sem-acesso.html'; throw new Error('403'); }
  const dest = $('me');
  if (dest) {
    let h = me.displayName || me.sam
      ? '<span class="who">' + esc(me.displayName || me.sam) + '</span>'
      : '';
    h += '<span class="role">Auditoria</span>';
    h += '<button type="button" id="sair">Sair</button>';
    dest.innerHTML = h;
    const sair = $('sair');
    if (sair) sair.addEventListener('click', async () => {
      try { await api('/api/logout', { method: 'POST' }); } catch (e) {}
      location.href = '../login.html';
    });
  }
  if (pagina) {
    document.querySelectorAll('.adm-nav a').forEach(a => {
      const on = a.getAttribute('data-pag') === pagina;
      a.classList.toggle('on', on);
      if (on) a.setAttribute('aria-current', 'page'); else a.removeAttribute('aria-current');
    });
  }
  return me;
}
