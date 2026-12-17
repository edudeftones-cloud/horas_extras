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

  $('mes').addEventListener('change', () => {
    const mes = $('mes').value;
    if (!mes) return;
    $('nome').value = nomeDaMes(mes);
    const [ano, m] = mes.split('-').map(Number);
    if (!$('inicio').value) $('inicio').value = iso(new Date(ano, m - 2, 20));
    if (!$('fim').value) $('fim').value = iso(new Date(ano, m - 1, 19));
  });

  const fmtNum = v => (v || 0).toLocaleString('pt-BR', { maximumFractionDigits: 1 });
  const fmtBRL = v => (v || 0).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });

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

  function renderExtrasCard(r) {
    if (!r) return '';
    const nOrf = (r.orfaos || []).length;
    const orfLabel = nOrf + (nOrf === 1 ? ' órfão' : ' órfãos');
    return '<div class="card">' +
      '<h4>Extras</h4>' +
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
        '<div class="blist"><h4>Órfãos <span class="tag">' + orfLabel + '</span></h4>' + itens(r.orfaos) + '</div>' +
        '<div class="blist"><h4>Resultado</h4>' + (r.sucesso === false
          ? '<div class="bad">Competência NÃO importada. ' + esc(r.erro || 'Verifique os erros.') + '</div>'
          : '<div class="off">Competência importada com ' +
            (r.secoes || 0).toLocaleString('pt-BR') + ' seções e ' + (r.lancamentos || 0).toLocaleString('pt-BR') +
            ' lançamentos.</div>') + '</div>' +
      '</div></div>';
  }

  function renderFolhaCard(r) {
    if (!r) return '';
    return '<div class="card">' +
      '<h4>Folha — ' + esc(r.competencia || '') + '</h4>' +
      '<div class="sgrid">' +
        '<div class="stat good"><div class="lbl">Lançamentos</div><div class="val">' + (r.lancamentos || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat good"><div class="lbl">Colaboradores</div><div class="val">' + (r.colaboradores || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat good"><div class="lbl">Horas</div><div class="val">' + fmtNum(r.horas) + '</div></div>' +
        '<div class="stat good"><div class="lbl">Valor</div><div class="val">' + fmtBRL(r.valor) + '</div></div>' +
      '</div>' +
      ((r.avisos || []).length ? '<div class="bgrid"><div class="blist"><h4>Avisos</h4>' + itens(r.avisos, 'warn') + '</div></div>' : '') +
      '</div>';
  }

  function renderDivCard(r) {
    if (!r) return '';
    return '<div class="card">' +
      '<h4>Divergências — ' + esc(r.competencia || '') + '</h4>' +
      (r.sucesso === false ? '<div class="bad">Divergências não importadas. ' + esc(r.erro || 'Verifique os erros abaixo.') + '</div>' : '') +
      '<div class="sgrid">' +
        '<div class="stat good"><div class="lbl">Lançamentos</div><div class="val">' + (r.lancamentos || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat good"><div class="lbl">Colaboradores</div><div class="val">' + (r.colaboradores || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat' + ((r.erros || []).length ? ' bad' : '') + '"><div class="lbl">Erros</div><div class="val">' + (r.erros || []).length.toLocaleString('pt-BR') + '</div></div>' +
      '</div>' +
      ((r.erros || []).length ? '<div class="bgrid"><div class="blist"><h4>Erros</h4>' + itens(r.erros, 'bad') + '</div></div>' : '') +
      ((r.avisos || []).length ? '<div class="bgrid"><div class="blist"><h4>Avisos</h4>' + itens(r.avisos, 'warn') + '</div></div>' : '') +
      '</div>';
  }

  function renderRes(r) {
    var html = '<h3>Resultado da importação</h3>';
    html += '<div class="off" style="margin-bottom:var(--sp-3)">Abas detectadas: <b>' + esc((r.abasDetectadas || []).join(', ')) + '</b></div>';
    html += renderExtrasCard(r.extras);
    html += renderFolhaCard(r.folha);
    html += renderDivCard(r.divergencias);
    res.innerHTML = html;
    res.hidden = false;
    res.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  frm.addEventListener('submit', async ev => {
    ev.preventDefault();
    aviso(erro, '', '');
    const arq = $('arquivo').files[0];
    if (!arq) { aviso(erro, 'Anexe o arquivo .xlsx.', 'err'); return; }
    if (!/\.xlsx$/i.test(arq.name)) { aviso(erro, 'O arquivo deve ter extensão .xlsx.', 'err'); return; }

    btn.disabled = true; btn.textContent = 'Importando…';
    const fd = new FormData();
    fd.append('arquivo', arq);
    const nome = ($('nome').value || '').trim();
    const inicio = $('inicio').value;
    const fim = $('fim').value;
    if (nome) fd.append('nome', nome);
    if (inicio) fd.append('inicio', inicio);
    if (fim) fd.append('fim', fim);

    try {
      const r = await api('/api/admin/import', { method: 'POST', body: fd });
      renderRes(r);
      // 200 não significa sucesso: cada aba traz o próprio `sucesso`. Sem isto, uma
      // importação de extras bloqueada aparecia como "Importação concluída".
      const falhas = [r.extras, r.folha, r.divergencias].filter(x => x && x.sucesso === false);
      if (falhas.length) {
        aviso(erro, falhas.map(x => x.erro).filter(Boolean).join(' ') || 'Parte da importação falhou. Veja o resultado abaixo.', 'err');
        toast('Importação com falha. Veja o resultado.', 'err');
      } else {
        toast('Importação concluída.', 'ok');
      }
      await carregarCompetencias();
      await carregarFolha();
      await carregarDiv();
    } catch (e) {
      aviso(erro, msgDe(e) || 'Falha na importação. Verifique a estrutura da planilha e tente novamente.', 'err');
    } finally {
      btn.disabled = false; btn.textContent = 'Importar';
    }
  });

  /* ---------- Tabelas (mantidas) ---------- */

  async function carregarCompetencias() {
    try {
      const lista = await api('/api/competencias');
      const tb = $('compsTb');
      $('compsVazio').hidden = lista.length > 0;
      $('compsVazio').innerHTML = lista.length ? '' : '<b>Nenhuma competência cadastrada.</b>';
      tb.innerHTML = lista.map(c =>
        '<tr>' +
          '<td><span class="pessoa">' + esc(c.nome) + '</span></td>' +
          '<td class="mono">' + esc(fmtData(c.periodoInicio)) + ' a ' + esc(fmtData(c.periodoFim)) + '</td>' +
          '<td>' + (c.ativa ? '<span class="st ok">Ativa</span>' : '<span class="st off">Inativa</span>') + '</td>' +
          '<td><div class="acts"><button type="button" class="btn danger mini" data-excluir="' + esc(c.id) + '" data-nome="' + esc(c.nome) + '">Excluir</button></div></td>' +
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

  async function carregarFolha() {
    try {
      const lista = await api('/api/admin/folha/competencias');
      $('folhaVazio').hidden = lista.length > 0;
      $('folhaVazio').innerHTML = lista.length ? '' : '<b>Nenhuma folha importada.</b>';
      $('folhaTb').innerHTML = lista.map(c =>
        '<tr>' +
          '<td><span class="pessoa">' + esc(c.nome) + '</span></td>' +
          '<td class="mono">' + esc(fmtDataHora(c.importadaEm)) + '</td>' +
          '<td><div class="acts"><button type="button" class="btn danger mini" data-excluir-folha="' + esc(c.id) + '" data-nome="' + esc(c.nome) + '">Excluir</button></div></td>' +
        '</tr>').join('');
    } catch (e) { /* silencioso */ }
  }

  $('folhaTb').addEventListener('click', async e => {
    const b = e.target.closest('button[data-excluir-folha]');
    if (!b) return;
    if (!confirm('Excluir a folha da competência "' + b.dataset.nome + '"?')) return;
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

  async function carregarDiv() {
    try {
      const lista = await api('/api/admin/divergencias/competencias');
      $('divVazio').hidden = lista.length > 0;
      $('divVazio').innerHTML = lista.length ? '' : '<b>Nenhuma divergência importada.</b>';
      $('divTbAdmin').innerHTML = lista.map(c =>
        '<tr>' +
          '<td><span class="pessoa">' + esc(c.nome) + '</span><br><span class="cell-sub mono">' + esc(fmtData(c.periodoInicio)) + ' a ' + esc(fmtData(c.periodoFim)) + '</span></td>' +
          '<td class="mono">' + esc(fmtDataHora(c.importadaEm)) + '</td>' +
          '<td><div class="acts"><button type="button" class="btn danger mini" data-excluir-div="' + esc(c.id) + '" data-nome="' + esc(c.nome) + '">Excluir</button></div></td>' +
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

  iniciar('import').then(carregarCompetencias).then(carregarFolha).then(carregarDiv).catch(() => {});
