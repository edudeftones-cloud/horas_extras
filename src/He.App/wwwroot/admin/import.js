  const frm = $('frm'), btn = $('btn'), erro = $('erro'), res = $('res');

  const MESES = ['Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho',
    'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro'];
  const nomeDaMes = (mes) => {
    if (!/^\d{4}-\d{2}$/.test(mes || '')) return '';
    const [ano, m] = mes.split('-');
    return MESES[Number(m) - 1] + '/' + ano;
  };
  const iso = (d) => d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0')
    + '-' + String(d.getDate()).padStart(2, '0');

  // Mês de competência → gera o nome e sugere o período (20 do mês anterior a 19 do mês).
  $('mes').addEventListener('change', () => {
    const mes = $('mes').value;
    if (!mes) return;
    $('nome').value = nomeDaMes(mes);
    const [ano, m] = mes.split('-').map(Number);
    if (!$('inicio').value) $('inicio').value = iso(new Date(ano, m - 2, 20));
    if (!$('fim').value) $('fim').value = iso(new Date(ano, m - 1, 19));
  });

  function itemRotulo(x) {
    if (typeof x === 'string') return x;
    if (!x || typeof x !== 'object') return String(x ?? '');
    const base = x.displayName || x.normNome || x.sam || '';
    const suf = x.sam && x.sam !== base ? ' (' + x.sam + ')' : '';
    return base ? base + suf : '(sem identificação)';
  }

  function itens(lista, cls) {
    if (!lista || !lista.length) return '<div class="off">Nenhum item.</div>';
    const amostra = lista.length <= 25 ? lista : lista.slice(0, 25);
    return '<ul>' + amostra.map(x => '<li class="' + (cls || '') + '">' + esc(itemRotulo(x)) + '</li>').join('')
      + (lista.length > 25 ? '<li class="' + (cls || '') + '">… e mais ' + (lista.length - 25).toLocaleString('pt-BR') + ' item(ns).</li>' : '')
      + '</ul>';
  }

  function renderRes(r) {
    const nOrf = (r.orfaos || []).length;
    const orfLabel = nOrf + (nOrf === 1 ? ' órfão' : ' órfãos');
    res.innerHTML =
      '<div class="sgrid">' +
        '<div class="stat good"><div class="lbl">Seções</div><div class="val">' + (r.secoes || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat good"><div class="lbl">Lançamentos</div><div class="val">' + (r.lancamentos || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat' + ((r.erros || []).length ? ' bad' : '') + '"><div class="lbl">Erros</div><div class="val">' + (r.erros || []).length.toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat' + ((r.avisos || []).length ? ' warn' : '') + '"><div class="lbl">Avisos</div><div class="val">' + (r.avisos || []).length.toLocaleString('pt-BR') + '</div></div>' +
      '</div>' +
      '<div class="bgrid">' +
        '<div class="blist"><h4>Erros <span class="tag">linhas desprezadas</span></h4>' + itens(r.erros, 'bad') + '</div>' +
        '<div class="blist"><h4>Avisos</h4>' + itens(r.avisos, 'warn') + '</div>' +
      '</div>' +
      '<div class="bgrid">' +
        '<div class="blist"><h4>Órfãos <span class="tag">' + orfLabel + '</span></h4>' +
          '<div class="off">Vínculos de AD cuja liderança não existe na nova competência (mantidos, sem vínculo).</div>' +
          itens(r.orfaos) + '</div>' +
        '<div class="blist"><h4>Resultado</h4><div class="off">Competência importada com ' +
          (r.secoes || 0).toLocaleString('pt-BR') + ' seções e ' + (r.lancamentos || 0).toLocaleString('pt-BR') +
          ' lançamentos. Confira o <a class="link" href="relatorio.html">relatório de acessos</a>.</div></div>' +
      '</div>';
    res.hidden = false;
    res.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  async function carregarCompetencias() {
    try {
      const lista = await api('/api/competencias');
      const tb = $('compsTb');
      $('compsVazio').hidden = lista.length > 0;
      $('compsVazio').innerHTML = lista.length ? '' : '<b>Nenhuma competência cadastrada.</b>';
      tb.innerHTML = lista.map(c =>
        '<tr>' +
          '<td><span class="pessoa">' + esc(c.nome) + '</span></td>' +
          '<td class="mono">' + fmtData(c.periodoInicio) + ' a ' + fmtData(c.periodoFim) + '</td>' +
          '<td>' + (c.ativa ? '<span class="st ok">Ativa</span>' : '<span class="st off">Inativa</span>') + '</td>' +
          '<td><div class="acts"><button type="button" class="btn danger mini" data-excluir="' + c.id + '" data-nome="' + esc(c.nome) + '">Excluir</button></div></td>' +
        '</tr>').join('');
    } catch (e) { /* silencioso */ }
  }

  $('compsTb').addEventListener('click', async e => {
    const b = e.target.closest('button[data-excluir]');
    if (!b) return;
    if (!confirm('Excluir a competência "' + b.dataset.nome + '"?\n\nOs dados (seções, lançamentos e eventos) serão removidos. Os vínculos do AD são mantidos.')) return;
    b.disabled = true;
    try {
      await api('/api/admin/competencias/' + encodeURIComponent(b.dataset.excluir), { method: 'DELETE' });
      toast('Competência excluída.', 'ok');
      await carregarCompetencias();
    } catch (err) {
      aviso(erro, msgDe(err) || 'Não foi possível excluir a competência.', 'err');
      b.disabled = false;
    }
  });

  frm.addEventListener('submit', async ev => {
    ev.preventDefault();
    aviso(erro, '', '');
    const mes = $('mes').value;
    const nome = $('nome').value.trim() || nomeDaMes(mes);
    const inicio = $('inicio').value, fim = $('fim').value;
    const arq = $('arquivo').files[0];
    if (!mes || !nome || !inicio || !fim || !arq) {
      aviso(erro, 'Informe o mês de competência, o período (início/fim) e anexe o arquivo .xlsx.', 'err');
      return;
    }
    if (fim < inicio) { aviso(erro, 'O fim do período não pode ser anterior ao início.', 'err'); return; }
    if (!/\.xlsx$/i.test(arq.name)) { aviso(erro, 'O arquivo deve ter extensão .xlsx.', 'err'); return; }

    btn.disabled = true; btn.textContent = 'Importando…';
    const fd = new FormData();
    fd.append('arquivo', arq);
    fd.append('nome', nome);
    fd.append('inicio', inicio);
    fd.append('fim', fim);
    try {
      const r = await api('/api/admin/import', { method: 'POST', body: fd });
      renderRes(r);
      toast('Importação concluída com sucesso.', 'ok');
      await carregarCompetencias();
    } catch (e) {
      aviso(erro, msgDe(e) || 'Falha na importação. Verifique a estrutura da planilha e tente novamente.', 'err');
    } finally {
      btn.disabled = false; btn.textContent = 'Importar';
    }
  });

  /* ---------- Folha (Evolução Mensal) ---------- */
  const frmFolha = $('frmFolha'), btnFolha = $('btnFolha'), folhaRes = $('folhaRes');
  const fmtNum = v => (v || 0).toLocaleString('pt-BR', { maximumFractionDigits: 1 });
  const fmtBRL = v => (v || 0).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });

  function renderFolhaRes(r) {
    folhaRes.innerHTML =
      '<div class="sgrid">' +
        '<div class="stat good"><div class="lbl">Competência</div><div class="val">' + esc(r.competencia) + '</div></div>' +
        '<div class="stat good"><div class="lbl">Lançamentos</div><div class="val">' + (r.lancamentos || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat good"><div class="lbl">Colaboradores</div><div class="val">' + (r.colaboradores || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat' + ((r.avisos || []).length ? ' warn' : '') + '"><div class="lbl">Avisos</div><div class="val">' + (r.avisos || []).length.toLocaleString('pt-BR') + '</div></div>' +
      '</div>' +
      '<div class="bgrid">' +
        '<div class="blist"><h4>Resumo</h4><div class="off">Horas: <b>' + fmtNum(r.horas) + '</b> · Valor: <b>' + fmtBRL(r.valor) + '</b>. Veja a aba <a class="link" href="../painel.html?aba=p4">Evolução Mensal</a>.</div></div>' +
        '<div class="blist"><h4>Avisos</h4>' + itens(r.avisos, 'warn') + '</div>' +
      '</div>';
    folhaRes.hidden = false;
    folhaRes.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  async function carregarFolha() {
    try {
      const lista = await api('/api/admin/folha/competencias');
      $('folhaVazio').hidden = lista.length > 0;
      $('folhaVazio').innerHTML = lista.length ? '' : '<b>Nenhuma folha importada.</b>';
      $('folhaTb').innerHTML = lista.map(c =>
        '<tr>' +
          '<td><span class="pessoa">' + esc(c.nome) + '</span></td>' +
          '<td class="mono">' + fmtDataHora(c.importadaEm) + '</td>' +
          '<td><div class="acts"><button type="button" class="btn danger mini" data-excluir-folha="' + c.id + '" data-nome="' + esc(c.nome) + '">Excluir</button></div></td>' +
        '</tr>').join('');
    } catch (e) { /* silencioso */ }
  }

  $('folhaTb').addEventListener('click', async e => {
    const b = e.target.closest('button[data-excluir-folha]');
    if (!b) return;
    if (!confirm('Excluir a folha da competência "' + b.dataset.nome + '"?\n\nOs lançamentos da folha serão removidos.')) return;
    b.disabled = true;
    try {
      await api('/api/admin/folha/competencias/' + encodeURIComponent(b.dataset.excluirFolha), { method: 'DELETE' });
      toast('Folha excluída.', 'ok');
      await carregarFolha();
    } catch (err) {
      aviso(erro, msgDe(err) || 'Não foi possível excluir a folha.', 'err');
      b.disabled = false;
    }
  });

  frmFolha.addEventListener('submit', async ev => {
    ev.preventDefault();
    aviso(erro, '', '');
    const comp = $('folhaComp').value.trim();
    const arq = $('folhaArquivo').files[0];
    if (!arq) { aviso(erro, 'Anexe o arquivo .xlsx da folha.', 'err'); return; }
    if (!/\.xlsx$/i.test(arq.name)) { aviso(erro, 'O arquivo deve ter extensão .xlsx.', 'err'); return; }
    if (comp && !/^\d{1,2}\/\d{4}$/.test(comp)) { aviso(erro, 'A competência deve estar no formato MM/AAAA.', 'err'); return; }

    btnFolha.disabled = true; btnFolha.textContent = 'Importando…';
    const fd = new FormData();
    fd.append('arquivo', arq);
    if (comp) fd.append('competencia', comp);
    try {
      const r = await api('/api/admin/folha/import', { method: 'POST', body: fd });
      renderFolhaRes(r);
      toast('Folha importada com sucesso.', 'ok');
      await carregarFolha();
    } catch (e) {
      aviso(erro, msgDe(e) || 'Falha na importação da folha. Verifique a estrutura da planilha.', 'err');
    } finally {
      btnFolha.disabled = false; btnFolha.textContent = 'Importar folha';
    }
  });

  /* ---------- Divergências ---------- */
  const frmDiv = $('frmDiv'), btnDiv = $('btnDiv'), divRes = $('divRes');

  function renderDivRes(r) {
    divRes.innerHTML =
      '<div class="sgrid">' +
        '<div class="stat good"><div class="lbl">Competência</div><div class="val">' + esc(r.competencia) + '</div></div>' +
        '<div class="stat good"><div class="lbl">Lançamentos</div><div class="val">' + (r.lancamentos || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat good"><div class="lbl">Colaboradores</div><div class="val">' + (r.colaboradores || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat' + ((r.avisos || []).length ? ' warn' : '') + '"><div class="lbl">Avisos</div><div class="val">' + (r.avisos || []).length.toLocaleString('pt-BR') + '</div></div>' +
      '</div>' +
      '<div class="bgrid">' +
        '<div class="blist"><h4>Resultado</h4><div class="off">Divergências importadas. Veja a aba <a class="link" href="../painel.html?aba=p5">Divergências</a>.</div></div>' +
        '<div class="blist"><h4>Avisos</h4>' + itens(r.avisos, 'warn') + '</div>' +
      '</div>';
    divRes.hidden = false;
    divRes.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  async function carregarDiv() {
    try {
      const lista = await api('/api/admin/divergencias/competencias');
      $('divVazio').hidden = lista.length > 0;
      $('divVazio').innerHTML = lista.length ? '' : '<b>Nenhuma divergência importada.</b>';
      $('divTbAdmin').innerHTML = lista.map(c =>
        '<tr>' +
          '<td><span class="pessoa">' + esc(c.nome) + '</span><br><span class="cell-sub mono">' + fmtData(c.periodoInicio) + ' a ' + fmtData(c.periodoFim) + '</span></td>' +
          '<td class="mono">' + fmtDataHora(c.importadaEm) + '</td>' +
          '<td><div class="acts"><button type="button" class="btn danger mini" data-excluir-div="' + c.id + '" data-nome="' + esc(c.nome) + '">Excluir</button></div></td>' +
        '</tr>').join('');
    } catch (e) { /* silencioso */ }
  }

  $('divTbAdmin').addEventListener('click', async e => {
    const b = e.target.closest('button[data-excluir-div]');
    if (!b) return;
    if (!confirm('Excluir as divergências "' + b.dataset.nome + '"?')) return;
    b.disabled = true;
    try {
      await api('/api/admin/divergencias/competencias/' + encodeURIComponent(b.dataset.excluirDiv), { method: 'DELETE' });
      toast('Divergências excluídas.', 'ok');
      await carregarDiv();
    } catch (err) {
      aviso(erro, msgDe(err) || 'Não foi possível excluir.', 'err');
      b.disabled = false;
    }
  });

  frmDiv.addEventListener('submit', async ev => {
    ev.preventDefault();
    aviso(erro, '', '');
    const arq = $('divArquivo').files[0];
    if (!arq) { aviso(erro, 'Anexe o arquivo .xlsx de divergências.', 'err'); return; }
    if (!/\.xlsx$/i.test(arq.name)) { aviso(erro, 'O arquivo deve ter extensão .xlsx.', 'err'); return; }

    btnDiv.disabled = true; btnDiv.textContent = 'Importando…';
    const fd = new FormData();
    fd.append('arquivo', arq);
    try {
      const r = await api('/api/admin/divergencias/import', { method: 'POST', body: fd });
      renderDivRes(r);
      toast('Divergências importadas com sucesso.', 'ok');
      await carregarDiv();
    } catch (e) {
      aviso(erro, msgDe(e) || 'Falha na importação de divergências.', 'err');
    } finally {
      btnDiv.disabled = false; btnDiv.textContent = 'Importar divergências';
    }
  });

  iniciar('import').then(carregarCompetencias).then(carregarFolha).then(carregarDiv).catch(() => {});
