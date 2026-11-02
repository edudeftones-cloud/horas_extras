/**
 * Standalone Loader — Permite painel.js rodar em file:// (local) ou conectado a servidor
 *
 * Modo 1: file:// (Local-First)
 *   - Lê dados de arquivo: 02_processados/dados_painel.js
 *   - Zero dependência de servidor
 *   - Zero risco de CORS
 *
 * Modo 2: Servidor
 *   - Conecta a /api/resultado
 *   - Modo corporativo (He.App em Docker)
 *
 * Uso:
 *   <script src="standalone-loader.js"></script>
 *   <script src="painel.js"></script>
 */

(function() {
  'use strict';

  // Estado global para painel.js usar
  window.PAINEL_STATE = {
    data: null,
    modo: null,
    erro: null,
    carregado: false
  };

  /**
   * Modo 1: Carregar dados locais (file://)
   */
  async function carregarLocal() {
    try {
      console.log('[Loader] Tentando carregar dados locais (file://)...');

      // Criar <script> dinâmico que carrega dados_painel.js
      const script = document.createElement('script');
      script.src = './02_processados/dados_painel.js';

      script.onload = function() {
        if (window.PAINEL_DATA) {
          console.log('[Loader] ✅ Dados locais carregados:', window.PAINEL_DATA);
          window.PAINEL_STATE.data = window.PAINEL_DATA;
          window.PAINEL_STATE.modo = 'local';
          window.PAINEL_STATE.carregado = true;

          // Disparar evento para painel.js saber que dados estão prontos
          document.dispatchEvent(new CustomEvent('painelDadosCarregados', {
            detail: window.PAINEL_DATA
          }));
        } else {
          throw new Error('PAINEL_DATA não definido em dados_painel.js');
        }
      };

      script.onerror = function() {
        console.warn('[Loader] ❌ Não conseguiu carregar dados_painel.js');
        window.PAINEL_STATE.erro = 'Arquivo dados_painel.js não encontrado na pasta 02_processados/';
        tentarServidor();
      };

      document.head.appendChild(script);
    } catch (e) {
      console.error('[Loader] Erro ao carregar local:', e);
      window.PAINEL_STATE.erro = e.message;
      tentarServidor();
    }
  }

  /**
   * Modo 2: Carregar do servidor
   */
  async function tentarServidor() {
    try {
      console.log('[Loader] Tentando conectar a servidor (/api/resultado)...');

      const resp = await fetch('/api/resultado', {
        method: 'GET',
        headers: {
          'Content-Type': 'application/json'
        }
      });

      if (!resp.ok) {
        throw new Error(`HTTP ${resp.status}`);
      }

      const data = await resp.json();
      console.log('[Loader] ✅ Dados do servidor carregados:', data);

      window.PAINEL_STATE.data = data;
      window.PAINEL_STATE.modo = 'servidor';
      window.PAINEL_STATE.carregado = true;

      document.dispatchEvent(new CustomEvent('painelDadosCarregados', {
        detail: data
      }));
    } catch (e) {
      console.error('[Loader] ❌ Erro ao conectar ao servidor:', e);
      window.PAINEL_STATE.erro = `Não conseguiu carregar dados: ${e.message}`;
      window.PAINEL_STATE.carregado = false;

      // Notificar painel.js do erro
      document.dispatchEvent(new CustomEvent('painelErro', {
        detail: window.PAINEL_STATE.erro
      }));
    }
  }

  /**
   * Inicializador: detecta modo e carrega dados
   */
  function inicializar() {
    console.log('[Loader] Inicializando...');
    console.log('[Loader] Protocolo:', window.location.protocol);
    console.log('[Loader] Origem:', window.location.origin);

    // Detectar modo
    if (window.location.protocol === 'file:') {
      // Mode file:// → carregar local
      carregarLocal();
    } else {
      // Mode http(s):// → tentar servidor primeiro
      tentarServidor();
    }
  }

  // Iniciar quando DOM estiver pronto
  if (document.readyState === 'loading') {
    console.log('[Loader] DOM ainda carregando, aguardando DOMContentLoaded...');
    document.addEventListener('DOMContentLoaded', inicializar);
  } else {
    console.log('[Loader] DOM já carregado, inicializando...');
    inicializar();
  }

  // Exportar funções para teste/debug
  window.PAINEL_LOADER = {
    estado: () => window.PAINEL_STATE,
    recarregar: () => {
      window.PAINEL_STATE = { data: null, modo: null, erro: null, carregado: false };
      inicializar();
    },
    modo: () => window.PAINEL_STATE.modo,
    dados: () => window.PAINEL_STATE.data,
    erro: () => window.PAINEL_STATE.erro
  };

  console.log('[Loader] ✅ Loader inicializado. Use window.PAINEL_LOADER para debug.');
})();
