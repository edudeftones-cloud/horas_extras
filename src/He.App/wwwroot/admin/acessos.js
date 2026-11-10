// Acessos temporários e vínculo AD em lote (aba Gestores). Depende de admin.js e gestores.js
// (PESSOAS, carregarPessoas). PRD 2026-11-10.
(() => {
  const acTb = $('acTb'), acVazio = $('acVazio');
  const dlgAc = $('dlg-acesso'), dlgSug = $('dlg-sug');
  let pessoaSel = null;          // { sid, sam, displayName }
  let SECOES = [];
  let SUG = [];

  // ── Lista de acessos ────────────────────────────────────────────────────
  async function carregarAcessos() {
    try {
      const lista = await api('/api/admin/acessos');
      acVazio.hidden = lista.length > 0;
      acVazio.innerHTML = lista.length ? '' : 'Nenhum acesso temporário concedido.';
      acTb.innerHTML = lista.map(a =>
        '<tr>' +
          '<td><span class="pessoa">' + esc(a.nome) + '</span><span class="sub2">por ' + esc(a.criadoPor) + ' em ' + esc(fmtDataHora(a.criadoEm)) + '</span></td>' +
          '<td>' + a.secoes.map(s => '<span class="sub2">' + esc(s) + '</span>').join('') +
            (a.incluiSubordinadas ? '<span class="lvl">+ subordinadas</span>' : '') + '</td>' +
          '<td>' + (a.validoAte ? esc(fmtData(a.validoAte)) : '<span class="muted">Sem data</span>') + '</td>' +
          '<td>' + esc(a.motivo) + '</td>' +
          '<td>' + (a.vigente ? '<span class="st ok">Vigente</span>' : '<span class="st off">Expirado</span>') + '</td>' +
          '<td><div class="acts"><button type="button" class="btn danger mini" data-ex="' + esc(a.id) + '">Excluir</button></div></td>' +
        '</tr>').join('');
    } catch (e) {
      acVazio.hidden = false;
      acVazio.textContent = msgDe(e) || 'Não foi possível carregar os acessos temporários.';
    }
  }

  acTb.addEventListener('click', async e => {
    const bt = e.target.closest('button[data-ex]');
    if (!bt) return;
    if (!confirm('Excluir este acesso temporário?\n\nA pessoa deixa de ver essas seções imediatamente. A operação fica registrada na auditoria.')) return;
    bt.disabled = true;
    try {
      await api('/api/admin/acessos/' + encodeURIComponent(bt.dataset.ex), { method: 'DELETE' });
      toast('Acesso excluído.', 'ok');
      await Promise.all([carregarAcessos(), carregarPessoas()]);
    } catch (err) {
      toast(msgDe(err) || 'Não foi possível excluir o acesso.', 'err');
      bt.disabled = false;
    }
  });

  // ── Adicionar acesso ────────────────────────────────────────────────────
  function renderSecoes() {
    const f = $('ac-filtro').value.trim().toLowerCase();
    const marcadas = new Set([...$('ac-secoes').querySelectorAll('input:checked')].map(i => i.value));
    const visiveis = SECOES.filter(s => !f || s.descricao.toLowerCase().includes(f) || (s.codigo || '').includes(f));
    $('ac-secoes').innerHTML = visiveis.map(s =>
      '<label><input type="checkbox" value="' + esc(s.descricao) + '"' + (marcadas.has(s.descricao) ? ' checked' : '') + '> ' +
      '<span>' + esc(s.descricao) + '</span><span class="cod">' + esc(s.codigo || 'só no mapa') + '</span></label>').join('')
      || '<div class="muted">Nenhuma seção encontrada.</div>';
    // marcações fora do filtro atual continuam valendo
    marcadas.forEach(v => {
      if (!visiveis.some(s => s.descricao === v)) {
        const h = document.createElement('input');
        h.type = 'checkbox'; h.value = v; h.checked = true; h.hidden = true;
        $('ac-secoes').appendChild(h);
      }
    });
  }

  async function abrirAcesso() {
    pessoaSel = null;
    $('ac-frm').reset();
    $('ac-cands').innerHTML = '';
    $('ac-pessoa').textContent = 'Nenhuma pessoa selecionada.';
    aviso($('ac-msg'), '', '');
    $('ac-secoes').innerHTML = '<div class="muted">Carregando seções…</div>';
    dlgAc.showModal();
    $('ac-q').focus();
    try {
      SECOES = await api('/api/admin/secoes');
      renderSecoes();
    } catch (e) {
      aviso($('ac-msg'), msgDe(e) || 'Não foi possível carregar as seções.', 'err');
    }
  }

  async function buscarPessoa() {
    const q = $('ac-q').value.trim();
    if (q.length < 3) { aviso($('ac-msg'), 'Digite ao menos 3 caracteres para buscar.', 'err'); return; }
    aviso($('ac-msg'), '', '');
    const bt = $('ac-buscar'); bt.disabled = true;
    try {
      const r = await api('/api/admin/ad/search' + qs({ q }));
      const res = r.resultados || [];
      $('ac-cands').innerHTML = res.length ? res.map(c =>
        '<div class="cand"><div class="dn">' + esc(c.displayName) + '<small>' + esc(c.sam) + '</small></div>' +
        '<button type="button" class="btn mini" data-sid="' + esc(c.sid) + '" data-sam="' + esc(c.sam) + '" data-dn="' + esc(c.displayName) + '">Selecionar</button></div>').join('')
        : '<div class="cards-empty">Nenhum usuário encontrado para “' + esc(q) + '”.</div>';
    } catch (e) {
      aviso($('ac-msg'), e.status === 429 ? 'Limite de buscas atingido. Aguarde cerca de 1 minuto.' : (msgDe(e) || 'Falha na busca ao diretório.'), 'err');
    } finally { bt.disabled = false; }
  }

  $('ac-cands').addEventListener('click', e => {
    const bt = e.target.closest('button[data-sid]');
    if (!bt) return;
    pessoaSel = { sid: bt.dataset.sid, sam: bt.dataset.sam, displayName: bt.dataset.dn };
    $('ac-pessoa').textContent = 'Selecionado: ' + pessoaSel.displayName + ' (' + pessoaSel.sam + ')';
    $('ac-cands').innerHTML = '';
  });

  $('ac-frm').addEventListener('submit', async e => {
    e.preventDefault();
    const secoes = [...$('ac-secoes').querySelectorAll('input:checked')].map(i => i.value);
    const motivo = $('ac-motivo').value.trim();
    if (!pessoaSel) { aviso($('ac-msg'), 'Busque e selecione a pessoa no diretório.', 'err'); return; }
    if (!secoes.length) { aviso($('ac-msg'), 'Marque ao menos uma seção.', 'err'); return; }
    if (!motivo) { aviso($('ac-msg'), 'Informe o motivo.', 'err'); $('ac-motivo').focus(); return; }
    const bt = $('ac-salvar'); bt.disabled = true;
    try {
      await api('/api/admin/acessos', {
        method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          nome: pessoaSel.displayName, sid: pessoaSel.sid, sam: pessoaSel.sam, displayName: pessoaSel.displayName,
          secoes, incluiSubordinadas: $('ac-sub').checked, motivo, validoAte: $('ac-ate').value || null
        })
      });
      dlgAc.close();
      toast('Acesso concedido a ' + pessoaSel.displayName + '.', 'ok');
      await Promise.all([carregarAcessos(), carregarPessoas()]);
    } catch (err) {
      aviso($('ac-msg'), msgDe(err) || 'Não foi possível conceder o acesso.', 'err');
    } finally { bt.disabled = false; }
  });

  // ── Sugerir contas AD em lote ──────────────────────────────────────────
  async function abrirSugestoes() {
    const sem = (PESSOAS || []).filter(p => p.status !== 'vinculado');
    $('sugTb').innerHTML = '';
    $('sug-confirmar').disabled = true;
    $('sug-resumo').textContent = '';
    dlgSug.showModal();
    if (!sem.length) { aviso($('sug-msg'), 'Todas as pessoas desta lista já têm vínculo.', ''); return; }
    aviso($('sug-msg'), 'Consultando o diretório para ' + sem.length + ' pessoas…', '');
    try {
      const LOTE = 200;   // limite do endpoint
      SUG = [];
      for (let i = 0; i < sem.length; i += LOTE) {
        const parte = sem.slice(i, i + LOTE);
        const r = await api('/api/admin/vinculos/sugestoes', {
          method: 'POST', headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ nomes: parte.map(p => p.pessoa || p.normNome) })
        });
        SUG.push(...r.sugestoes.map((s, j) => ({ ...s, normNome: parte[j].normNome })));
      }
      aviso($('sug-msg'), '', '');
      renderSugestoes();
    } catch (e) {
      aviso($('sug-msg'), e.status === 503 ? 'Diretório (AD) indisponível. Tente novamente em instantes.'
        : e.status === 429 ? 'Limite de consultas ao AD atingido. Aguarde cerca de 1 minuto.'
        : (msgDe(e) || 'Falha ao sugerir.'), 'err');
    }
  }

  const ROTULO_SUG = { exato: ['ok', 'Nome idêntico'], parcial: ['warn-st', 'Parecido'], multiplo: ['warn-st', 'Vários'], nenhum: ['off', 'Não encontrado'] };

  function renderSugestoes() {
    $('sugTb').innerHTML = SUG.map((s, i) => {
      const livres = s.candidatos.filter(c => !c.jaVinculado);
      const opts = '<option value="">— escolher —</option>' + livres.map(c =>
        '<option value="' + esc(c.sid) + '"' + (!s.homonimo && s.sugerido && s.sugerido.sid === c.sid && !c.jaVinculado ? ' selected' : '') + '>'
        + esc(c.displayName + ' (' + c.sam + ')') + '</option>').join('');
      const [cls, txt] = s.homonimo ? ['warn-st', 'Mesmo nome, 2+ matrículas — confirme'] : (ROTULO_SUG[s.status] || ['off', s.status]);
      const pre = s.status === 'exato' && s.sugerido && !s.sugerido.jaVinculado && !s.homonimo;
      return '<tr>' +
        '<td><input type="checkbox" data-i="' + i + '"' + (pre ? ' checked' : '') + (livres.length ? '' : ' disabled') + ' aria-label="Vincular ' + esc(s.nome) + '"></td>' +
        '<td><span class="pessoa">' + esc(s.nome) + '</span><span class="st ' + cls + '">' + esc(txt) + '</span></td>' +
        '<td>' + (livres.length ? '<select class="sug-sel" data-i="' + i + '" aria-label="Conta AD de ' + esc(s.nome) + '">' + opts + '</select>'
          : '<span class="muted">Busque manualmente (botão Vincular)</span>') + '</td>' +
      '</tr>';
    }).join('');
    atualizarResumo();
  }

  function selecionados() {
    return [...$('sugTb').querySelectorAll('input[type=checkbox]:checked')].map(ch => {
      const i = Number(ch.dataset.i);
      const sid = $('sugTb').querySelector('select[data-i="' + i + '"]')?.value;
      const c = SUG[i].candidatos.find(x => x.sid === sid);
      return c ? { sid: c.sid, sam: c.sam, displayName: c.displayName, normNome: SUG[i].normNome } : null;
    });
  }

  function atualizarResumo() {
    const sel = selecionados();
    const validos = sel.filter(Boolean).length;
    $('sug-resumo').textContent = validos + ' selecionado(s)' + (sel.length > validos ? ' · ' + (sel.length - validos) + ' sem conta escolhida' : '');
    $('sug-confirmar').disabled = validos === 0 || sel.length > validos;
  }

  $('sugTb').addEventListener('change', e => {
    if (e.target.matches('select')) {
      const ch = $('sugTb').querySelector('input[data-i="' + e.target.dataset.i + '"]');
      if (ch) ch.checked = !!e.target.value;
    }
    atualizarResumo();
  });

  $('sug-confirmar').addEventListener('click', async () => {
    const itens = selecionados().filter(Boolean);
    if (!itens.length) return;
    if (!confirm('Vincular ' + itens.length + ' pessoa(s) às contas AD escolhidas?\n\nCada vínculo fica registrado na auditoria.')) return;
    const bt = $('sug-confirmar'); bt.disabled = true;
    try {
      const r = await api('/api/admin/vinculos/lote', {
        method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ itens })
      });
      dlgSug.close();
      toast(r.vinculados + ' vínculo(s) criado(s)' + (r.falhas.length ? ' · ' + r.falhas.length + ' falha(s): conta ou nome já vinculado' : '') + '.',
        r.falhas.length ? 'err' : 'ok');
      await carregarPessoas();
    } catch (e) {
      aviso($('sug-msg'), msgDe(e) || 'Não foi possível vincular.', 'err');
      bt.disabled = false;
    }
  });

  // ── eventos ─────────────────────────────────────────────────────────────
  $('novo-acesso').addEventListener('click', abrirAcesso);
  $('sugerir').addEventListener('click', abrirSugestoes);
  $('ac-buscar').addEventListener('click', buscarPessoa);
  $('ac-q').addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); buscarPessoa(); } });
  $('ac-filtro').addEventListener('input', renderSecoes);
  $('ac-fechar').addEventListener('click', () => dlgAc.close());
  $('sug-fechar').addEventListener('click', () => dlgSug.close());
  [dlgAc, dlgSug].forEach(d => d.addEventListener('click', e => { if (e.target === d) d.close(); }));
  $('recarregar').addEventListener('click', carregarAcessos);

  carregarAcessos();
})();
