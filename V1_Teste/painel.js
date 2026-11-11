/**
 * Painel Executivo — Dashboard de Horas Extras
 *
 * Renderiza os dados carregados pelo standalone-loader.js
 * Funciona tanto em file:// quanto conectado a servidor
 */

(function() {
  'use strict';

  /**
   * Aguardar dados carregarem e renderizar
   */
  function aguardarErenderizar() {
    // Escutar evento de dados carregados
    document.addEventListener('painelDadosCarregados', function(e) {
      console.log('[Painel] Dados carregados! Renderizando...');
      renderizar(e.detail);
    });

    // Escutar erro
    document.addEventListener('painelErro', function(e) {
      console.error('[Painel] Erro ao carregar dados:', e.detail);
      renderizarErro(e.detail);
    });

    // Timeout: se não carregar em 5s, mostrar erro
    setTimeout(function() {
      if (!window.PAINEL_STATE.carregado) {
        console.warn('[Painel] Timeout: dados não carregaram em 5s');
        if (!window.PAINEL_STATE.data) {
          renderizarErro('Timeout ao carregar dados. Verifique se arquivo dados_painel.js existe em 02_processados/');
        }
      }
    }, 5000);
  }

  /**
   * Renderizar painel com dados
   */
  function renderizar(data) {
    const container = document.getElementById('painel-container');
    if (!container) return;

    try {
      // Validar dados
      if (!data || !data.lancamentos) {
        throw new Error('Dados inválidos: falta campo "lancamentos"');
      }

      console.log('[Painel] Renderizando com', data.lancamentos.length, 'lançamentos');

      // Calcular métricas
      const metricas = calcularMetricas(data);

      // Renderizar HTML
      container.innerHTML = `
        <div class="painel">
          <header class="painel-header">
            <h1>📊 Dashboard Horas Extras</h1>
            <p class="periodo">${data.periodo || 'Período desconhecido'}</p>
            <p class="empresa">${data.empresa || 'Empresa'}</p>
            <p class="modo-badge"><span class="badge badge-${window.PAINEL_STATE.modo}">${window.PAINEL_STATE.modo === 'local' ? '📁 Local' : '🌐 Servidor'}</span></p>
          </header>

          <section class="metricas">
            ${renderizarCard('💰 Custo Total HE', `R$ ${metricas.custoTotal.toLocaleString('pt-BR', {minimumFractionDigits: 2})}`, 'grande')}
            ${renderizarCard('📊 Lançamentos Válidos', metricas.validos.toString(), 'médio')}
            ${renderizarCard('⚠️ Quarentena', metricas.quarentena.toString(), 'médio')}
            ${renderizarCard('👥 Colaboradores', metricas.colaboradores.toString(), 'médio')}
          </section>

          <section class="tabela">
            <h2>Top 5 Colaboradores (por minutos)</h2>
            <table>
              <thead>
                <tr>
                  <th>Chapa</th>
                  <th>Nome</th>
                  <th>Minutos</th>
                  <th>Horas</th>
                </tr>
              </thead>
              <tbody>
                ${metricas.topColaboradores.map(c => `
                  <tr>
                    <td>${c.chapa}</td>
                    <td>${c.nome}</td>
                    <td>${c.minutos}</td>
                    <td>${(c.minutos / 60).toFixed(1)}</td>
                  </tr>
                `).join('')}
              </tbody>
            </table>
          </section>

          <section class="qualidade">
            <h2>Qualidade dos Dados</h2>
            <div class="barra-progresso">
              <div class="barra" style="width: ${(metricas.validos / metricas.total * 100).toFixed(1)}%"></div>
            </div>
            <p>${metricas.validos} de ${metricas.total} registros válidos (${(metricas.validos / metricas.total * 100).toFixed(1)}%)</p>
          </section>

          <footer class="painel-footer">
            <p>⚠️ Documento gerencial. Não é parecer jurídico. Para temas legais, consulte advogado.</p>
            <p>Modo: ${window.PAINEL_STATE.modo === 'local' ? 'Arquivo Local' : 'Servidor'}</p>
          </footer>
        </div>
      `;

      console.log('[Painel] ✅ Renderizado com sucesso');
    } catch (e) {
      console.error('[Painel] Erro ao renderizar:', e);
      renderizarErro(e.message);
    }
  }

  /**
   * Renderizar card métrica
   */
  function renderizarCard(titulo, valor, tamanho = 'médio') {
    const classes = `card card-${tamanho}`;
    return `<div class="${classes}"><strong>${titulo}</strong><p>${valor}</p></div>`;
  }

  /**
   * Calcular métricas dos dados
   */
  function calcularMetricas(data) {
    const lancamentos = data.lancamentos || [];
    const qualidade = data.qualidade || {};

    // Agrupar por colaborador
    const colaboradores = {};
    lancamentos.forEach(l => {
      if (!colaboradores[l.chapa]) {
        colaboradores[l.chapa] = {
          chapa: l.chapa,
          nome: l.nome || 'Desconhecido',
          minutos: 0
        };
      }
      colaboradores[l.chapa].minutos += (l.minutos || 0);
    });

    // Top 5
    const topColaboradores = Object.values(colaboradores)
      .sort((a, b) => b.minutos - a.minutos)
      .slice(0, 5);

    // Custo (estimado em R$ 50/hora)
    const custoTotal = (lancamentos.reduce((acc, l) => acc + (l.minutos || 0), 0) / 60) * 50;

    return {
      custoTotal,
      colaboradores: Object.keys(colaboradores).length,
      validos: qualidade.validas || lancamentos.length,
      quarentena: qualidade.quarentena || 0,
      total: qualidade.total || lancamentos.length,
      topColaboradores
    };
  }

  /**
   * Renderizar erro
   */
  function renderizarErro(mensagem) {
    const container = document.getElementById('painel-container');
    if (!container) return;

    container.innerHTML = `
      <div class="erro">
        <h1>❌ Erro ao Carregar Dados</h1>
        <p>${mensagem}</p>
        <p><strong>Solução:</strong></p>
        <ul>
          <li>Verifique se arquivo <code>02_processados/dados_painel.js</code> existe</li>
          <li>Verifique o console (F12) para mais detalhes</li>
          <li>Se usar modo servidor, verifique se servidor está online</li>
        </ul>
        <p><a href="javascript:location.reload()">Recarregar página</a></p>
      </div>
    `;
  }

  // Inicializar quando documento estiver pronto
  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', aguardarERendizar);
  } else {
    aguardarERendizar();
  }

  console.log('[Painel] ✅ Painel.js carregado. Aguardando dados...');
})();
