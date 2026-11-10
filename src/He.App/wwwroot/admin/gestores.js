  const comp = $('comp'), tb = $('tb'), vazio = $('vazio'), erro = $('erro');
  const drawer = $('drawer'), qEl = $('q'), cands = $('cands'), buscaMsg = $('busca-msg');
  let alvo = null;            // pessoa em processo de vínculo
  let PESSOAS = [];
  let emBusca = false;
  const semVinculo = 'Sem vínculo';

  const ROTULO_ORIGEM = { mapa: 'Mapa mensal', titular: 'Titular (RH)', manual: 'Temporário' };
  function chipsOrigem(origens) {
    return (origens || []).map(o => '<span class="st ' + (o === 'manual' ? 'warn-st' : o === 'titular' ? 'teal' : 'off') + '">'
      + esc(ROTULO_ORIGEM[o] || o) + '</span>').join(' ') || '<span class="muted">—</span>';
  }

  function chipsNiveis(niveis) {
    return (niveis || []).map(n => '<span class="lvl">' + esc(n) + '</span>').join('') || '<span class="muted">—</span>';
  }

  function renderPessoas(lista) {
    PESSOAS = lista || [];
    const semV = PESSOAS.filter(p => p.status !== 'vinculado').length;
    $('tcount').textContent = PESSOAS.length.toLocaleString('pt-BR') + ' pessoas com acesso previsto · '
      + semV.toLocaleString('pt-BR') + ' sem vínculo AD';
    vazio.hidden = PESSOAS.length > 0;
    vazio.innerHTML = PESSOAS.length ? '' :
      '<b>Nenhuma pessoa</b><br>Importe a planilha da competência ou a base de gestores do RH em <a class="link" href="import.html">Importar</a>.';
    tb.innerHTML = PESSOAS.map(p => {
      const vin = p.vinculo;
      const st = p.status === 'vinculado'
        ? '<span class="st ok">Vinculado</span>'
        : '<span class="st off">' + semVinculo + '</span>';
      let acao = vin
        ? '<button type="button" class="btn danger mini" data-d="1" data-sid="' + esc(vin.sid) + '">Desvincular</button>'
        : '<button type="button" class="btn mini" data-v="1">Vincular</button>';
      (p.titulares || []).filter(t => !t.excluido).forEach(t => {
        acao += '<button type="button" class="btn danger mini" data-t="' + esc(t.id) + '" title="Retira o acesso de titular até ser reativado">Excluir titular</button>';
      });
      (p.titulares || []).filter(t => t.excluido && t.situacao !== 'Desligado').forEach(t => {
        acao += '<button type="button" class="btn mini" data-r="' + esc(t.id) + '" title="Devolve o acesso de titular excluído">Reativar titular</button>';
      });
      const excluido = (p.titulares || []).length > 0 && p.titulares.every(t => t.excluido)
        ? '<span class="sub2">Titular excluído (continua excluído nas importações da base até ser reativado)</span>' : '';
      return '<tr>' +
        '<td><span class="pessoa">' + esc(p.pessoa || p.normNome) + '</span><span class="sub2">' + esc(p.area || '') + '</span>' + excluido + '</td>' +
        '<td>' + chipsOrigem(p.origens) + '</td>' +
        '<td>' + chipsNiveis(p.niveis) + '</td>' +
        '<td class="num">' + (p.numeroSecoes ?? 0).toLocaleString('pt-BR') + '</td>' +
        '<td>' + (vin ? '<span class="vin">' + esc(vin.sam) + '</span>' : '<span class="muted">—</span>') + '</td>' +
        '<td>' + st + '</td>' +
        '<td><div class="acts">' + acao + '</div></td>' +
      '</tr>';
    }).join('');
  }

  function mostrarSemCompensa() {
    tb.innerHTML = '';
    $('tcount').textContent = '';
    vazio.hidden = false;
    vazio.innerHTML = '<b>Ninguém com acesso previsto ainda.</b><br>Importe a planilha mensal ou a base de gestores do RH em <a class="link" href="import.html">Importar</a> para começar.';
    $('tool-note').textContent = 'Nenhuma competência disponível.';
  }

  async function carregarCompetencias() {
    const lista = await api('/api/competencias');
    const cur = comp.value;
    comp.innerHTML = lista.map(c => '<option value="' + esc(c.id) + '"' + (c.ativa ? ' data-ativa="1"' : '') + '>' + esc(c.nome) + '</option>').join('')
      || '<option value="">—</option>';
    // Sem competência ainda: os titulares da base do RH e os acessos temporários continuam
    // listados (precisam ser vinculados ao AD antes da 1ª planilha mensal).
    if (lista.length === 0) { await carregarPessoas(); return; }
    const ativa = lista.find(c => c.ativa);
    const fromUrl = param('comp');
    comp.value = lista.some(c => String(c.id) === fromUrl) ? fromUrl
      : (lista.some(c => String(c.id) === cur) ? cur : (ativa ? ativa.id : lista[0].id));
    await carregarPessoas();
  }

  async function carregarPessoas() {
    aviso(erro, '', '');
    const id = comp.value;
    if (id) {
      setParam('comp', id);
      const nomeComp = comp.options[comp.selectedIndex]?.textContent || id;
      $('tool-note').textContent = 'Pessoas-líder da competência ' + nomeComp + '.';
    } else {
      $('tool-note').textContent = 'Nenhuma competência importada: listando só titulares da base do RH e acessos temporários.';
    }
    try {
      const r = await api('/api/admin/pessoas' + qs({ competenciaId: id }));
      if (!id && !(r.pessoas || []).length) { mostrarSemCompensa(); return; }
      renderPessoas(r.pessoas || []);
    } catch (e) {
      tb.innerHTML = '';
      $('tcount').textContent = '';
      vazio.hidden = false;
      vazio.innerHTML = '<b>Não foi possível carregar as pessoas.</b><br>' + esc(msgDe(e) || 'Tente novamente.');
    }
  }

  function fecharDrawer() { if (drawer.open) drawer.close(); alvo = null; qEl.value = ''; cands.innerHTML = ''; aviso(buscaMsg, '', ''); }

  function abrirVincular(p) {
    alvo = p;
    $('drawer-who').textContent = (p.pessoa || p.normNome) + ' · ' + (p.area || '') + ' · ' + (p.niveis || []).join(' / ');
    cands.innerHTML = '';
    drawer.showModal();
    aviso(buscaMsg, 'Busque o usuário no diretório pelo nome (mínimo 3 caracteres).', '');
    qEl.focus();
  }

  async function buscarAD() {
    const q = qEl.value.trim();
    aviso(buscaMsg, '', '');
    if (q.length < 3) { aviso(buscaMsg, 'Digite ao menos 3 caracteres para buscar.', 'err'); return; }
    if (emBusca) return;
    emBusca = true;
    const bt = $('buscar'); bt.disabled = true;
    try {
      const r = await api('/api/admin/ad/search' + qs({ q }));
      const res = r.resultados || [];
      if (!res.length) { cands.innerHTML = '<div class="cards-empty">Nenhum usuário encontrado para “' + esc(q) + '”.</div>'; return; }
      cands.innerHTML = res.map(c =>
        '<div class="cand">' +
          '<div class="dn">' + esc(c.displayName) + '<small>' + esc(c.sam) + '</small></div>' +
          '<button type="button" class="btn mini" data-sel-sid="' + esc(c.sid) + '" data-sel-sam="' + esc(c.sam) + '" data-sel-dn="' + esc(c.displayName) + '">Selecionar</button>' +
        '</div>').join('');
    } catch (e) {
      aviso(buscaMsg, (e.status === 429 ? 'Limite de buscas atingido. Aguarde cerca de 1 minuto e tente novamente.' : (msgDe(e) || 'Falha na busca ao diretório.')) , 'err');
    } finally {
      emBusca = false; bt.disabled = false;
    }
  }

  async function vincular(bt) {
    bt.disabled = true;
    const body = { sid: bt.dataset.selSid, sam: bt.dataset.selSam, displayName: bt.dataset.selDn, normNome: alvo.normNome };
    try {
      await api('/api/admin/vinculos', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
      toast('Vínculo criado: ' + body.displayName + ' → ' + (alvo.pessoa || alvo.normNome) + '.', 'ok');
      fecharDrawer();
      await carregarPessoas();
    } catch (e) {
      if (e.status === 409) {
        aviso(buscaMsg, msgDe(e) || 'SID ou nome já vinculado a outro gestor. Escolha outro candidato.', 'err');
        cands.innerHTML = '';
      } else {
        aviso(buscaMsg, msgDe(e) || 'Não foi possível vincular. Tente novamente.', 'err');
      }
      bt.disabled = false;
    }
  }

  async function desvincular(bt) {
    const tr = bt.closest('tr');
    const sam = (tr && tr.querySelector('.vin')) ? tr.querySelector('.vin').textContent : 'o gestor';
    if (!confirm('Desvincular este gestor do AD?\n\nO acesso dele ao painel será revogado e os eventos deixarão de ser atribuídos. A operação fica registrada na auditoria.')) return;
    bt.disabled = true;
    try {
      await api('/api/admin/vinculos/' + encodeURIComponent(bt.dataset.sid), { method: 'DELETE' });
      toast('Gestor desvinculado.', 'ok');
      await carregarPessoas();
    } catch (e) {
      aviso(erro, msgDe(e) || 'Não foi possível desvincular. Tente novamente.', 'err');
      bt.disabled = false;
    }
  }

  async function excluirTitular(bt) {
    if (!confirm('Excluir este titular?\n\nEle deixa de ver as seções da função de confiança até ser reativado. A exclusão continua valendo nas importações da base de gestores. Acessos pelo mapa mensal ou temporários continuam. A operação fica registrada na auditoria.')) return;
    bt.disabled = true;
    try {
      await api('/api/admin/titulares/' + encodeURIComponent(bt.dataset.t), { method: 'DELETE' });
      toast('Titular excluído.', 'ok');
      await carregarPessoas();
    } catch (e) {
      aviso(erro, msgDe(e) || 'Não foi possível excluir o titular.', 'err');
      bt.disabled = false;
    }
  }

  async function reativarTitular(bt) {
    if (!confirm('Reativar este titular?\n\nEle volta a ver as seções da função de confiança, inclusive nas próximas importações da base. A operação fica registrada na auditoria.')) return;
    bt.disabled = true;
    try {
      await api('/api/admin/titulares/' + encodeURIComponent(bt.dataset.r) + '/reativar', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '{}' });
      toast('Titular reativado.', 'ok');
      await carregarPessoas();
    } catch (e) {
      aviso(erro, msgDe(e) || 'Não foi possível reativar o titular.', 'err');
      bt.disabled = false;
    }
  }

  tb.addEventListener('click', e => {
    const v = e.target.closest('button[data-v]');
    const d = e.target.closest('button[data-d]');
    const t = e.target.closest('button[data-t]');
    const r = e.target.closest('button[data-r]');
    if (t) { excluirTitular(t); return; }
    if (r) { reativarTitular(r); return; }
    if (v) {
      const tr = v.closest('tr');
      const idx = [...tb.querySelectorAll('tr')].indexOf(tr);
      const p = PESSOAS[idx];
      if (p) abrirVincular(p);
    } else if (d) {
      desvincular(d);
    }
  });

  cands.addEventListener('click', e => {
    const bt = e.target.closest('button[data-sel-sid]');
    if (bt && alvo) vincular(bt);
  });

  $('buscar').addEventListener('click', buscarAD);
  qEl.addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); buscarAD(); } });
  $('fechar').addEventListener('click', fecharDrawer);
  drawer.addEventListener('click', e => { if (e.target === drawer) fecharDrawer(); });
  $('recarregar').addEventListener('click', () => { if (comp.value) carregarPessoas(); else carregarCompetencias(); });
  comp.addEventListener('change', carregarPessoas);

  iniciar('gestores').then(carregarCompetencias).catch(() => {});
