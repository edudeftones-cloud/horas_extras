    const $ = id => document.getElementById(id);
    const erro = $('erro');
    const btn = $('btn');
    const mostrar = msg => { erro.textContent = msg; erro.hidden = false; };
    const primeiroCampo = () => (!$('usuario').value.trim() ? $('usuario') : $('senha'));

    (async () => {
      try {
        const r = await fetch('/api/me', { credentials: 'same-origin' });
        if (r.ok) location.href = 'painel.html';
      } catch (e) {}
    })();

    $('frm').addEventListener('submit', async ev => {
      ev.preventDefault();
      erro.hidden = true;
      const usuario = $('usuario').value.trim();
      const senha = $('senha').value;
      if (!usuario || !senha) { mostrar('Informe usuário e senha.'); primeiroCampo().focus(); return; }
      btn.disabled = true; btn.textContent = 'Entrando…';
      try {
        const af = await fetch('/api/antiforgery', { credentials: 'same-origin' });
        const token = (await af.json()).requestToken;
        const r = await fetch('/api/login', {
          method: 'POST',
          credentials: 'same-origin',
          headers: { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': token },
          body: JSON.stringify({ usuario, senha })
        });
        if (r.ok) { location.href = 'painel.html'; return; }
        const msgs = {
          400: 'Não foi possível entrar. Recarregue a página e tente novamente.',
          401: 'Usuário ou senha inválidos.',
          429: 'Muitas tentativas. Aguarde alguns minutos e tente novamente.',
          503: 'Serviço indisponível, tente mais tarde.'
        };
        mostrar(msgs[r.status] || 'Não foi possível entrar. Tente novamente.');
        primeiroCampo().focus();
      } catch (e) {
        mostrar('Não foi possível entrar. Tente novamente.');
      }
      btn.disabled = false; btn.textContent = 'Entrar';
    });
