    const $ = id => document.getElementById(id);
    (async () => {
      try {
        const r = await fetch('/api/me', { credentials: 'same-origin' });
        if (r.ok) {
          const me = await r.json();
          if (me.contatoRh) {
            const b = document.createElement('b');
            b.textContent = me.contatoRh;
            $('canal').textContent = 'Para liberar o acesso, entre em contato pelo e-mail ';
            $('canal').appendChild(b);
            $('canal').append('.');
          }
        }
      } catch (e) {}
    })();
    $('btn').addEventListener('click', async () => {
      try {
        const af = await fetch('/api/antiforgery', { credentials: 'same-origin' });
        const token = (await af.json()).requestToken;
        await fetch('/api/logout', { method: 'POST', credentials: 'same-origin', headers: { 'X-XSRF-TOKEN': token } });
      } catch (e) {}
      location.href = 'login.html';
    });
