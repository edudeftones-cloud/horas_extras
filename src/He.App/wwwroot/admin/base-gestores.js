// Importação da BASE_GESTOR do RH (titulares + hierarquia), com prévia antes de gravar.
// Depende de admin.js. PRD 2026-11-10.
(() => {
  const msg = $('base-msg'), res = $('base-res'), arq = $('base-arq');

  async function carregarAtual() {
    try {
      const b = await api('/api/admin/base-gestores');
      const i = b.importacao;
      const ativos = b.titulares.filter(t => !t.excluido).length;
      $('base-atual').textContent = i
        ? 'Base atual: ' + i.arquivo + ' · importada em ' + fmtDataHora(i.importadaEm) + ' por ' + i.usuario + ' · '
          + i.secoes + ' seções · ' + ativos + ' de ' + i.titulares + ' titulares com acesso.'
        : 'Nenhuma base importada ainda.';
    } catch (e) {
      $('base-atual').textContent = msgDe(e) || 'Não foi possível ler a base atual.';
    }
  }

  const lista = (titulo, itens) => itens && itens.length
    ? '<div class="hint2"><b>' + esc(titulo) + ' (' + itens.length + ')</b></div><div class="prev-lista">'
      + itens.map(x => esc(x)).join('<br>') + '</div>'
    : '';

  async function enviar(confirmar) {
    const f = arq.files && arq.files[0];
    if (!f) { aviso(msg, 'Escolha a planilha BASE_GESTOR (.xlsx).', 'err'); return; }
    const fd = new FormData();
    fd.append('arquivo', f);
    fd.append('confirmar', confirmar ? 'true' : 'false');
    aviso(msg, confirmar ? 'Importando…' : 'Lendo a planilha…', '');
    $('base-previa').disabled = true;
    try {
      const r = await api('/api/admin/base-gestores/import', { method: 'POST', body: fd });
      if (confirmar) {
        res.hidden = true;
        aviso(msg, 'Base importada: ' + r.titulares + ' titulares e ' + r.secoes + ' seções. Vincule as contas AD na aba Gestores.', 'ok');
        toast('Base de gestores importada.', 'ok');
        arq.value = '';
        await carregarAtual();
        return;
      }
      aviso(msg, '', '');
      res.hidden = false;
      res.innerHTML =
        '<div class="hint2">Prévia — nada foi gravado ainda.</div>' +
        '<p><b>' + r.titulares + '</b> titulares · <b>' + r.secoes + '</b> seções' +
          (r.semAcessoNaPlanilha ? ' · ' + r.semAcessoNaPlanilha + ' desligado(s) entram sem acesso' : '') + '</p>' +
        (r.excluidosManualmenteMantidos
          ? '<p>' + r.excluidosManualmenteMantidos + ' titular(es) excluído(s) manualmente continuam excluídos</p>'
          : '') +
        lista('Entram', r.entram) + lista('Saem', r.saem) +
        lista('Seções da competência ativa sem correspondência na base (continuam só pelo mapa mensal)', r.secoesCompetenciaSemBase) +
        lista('Avisos', r.avisos) +
        '<div class="frm-actions"><span class="hint-form">Substitui a base inteira. Exclusões manuais de titulares são mantidas.</span>' +
        '<button id="base-confirmar" class="btn primary" type="button">Confirmar importação</button></div>';
      $('base-confirmar').addEventListener('click', () => enviar(true));
    } catch (e) {
      res.hidden = true;
      const erros = e.body && Array.isArray(e.body.erros) ? e.body.erros : [];
      aviso(msg, e.status === 429 ? 'Limite de importações por hora atingido. Tente mais tarde.'
        : (erros.length ? erros.join(' · ') : (msgDe(e) || 'Falha ao ler a planilha.')), 'err');
    } finally {
      $('base-previa').disabled = false;
    }
  }

  $('base-frm').addEventListener('submit', e => { e.preventDefault(); enviar(false); });
  arq.addEventListener('change', () => { res.hidden = true; aviso(msg, '', ''); });
  carregarAtual();
})();
