import { test, expect } from '@playwright/test';
import { loginPainel } from '../helpers/ui';

// Nome vindo da planilha com HTML. Não pode virar elemento no DOM.
const PAYLOAD = '<img src=x onerror=alert(1)>';

test.describe('nomes da planilha são tratados como texto', () => {
  test('diretoria com HTML não cria elemento no seletor de filtro', async ({ page }) => {
    let dialogos = 0;
    page.on('dialog', (d) => { dialogos++; void d.dismiss(); });
    await loginPainel(page, 'admin');

    // Mesmo caminho de renderização de painel.js (options()) com o valor cru da planilha.
    await page.evaluate((v) => {
      const sel = document.getElementById('fDir') as HTMLSelectElement;
      (globalThis as any).options(sel, [v], 'Todas as diretorias');
    }, PAYLOAD);

    await expect(page.locator('#fDir img')).toHaveCount(0);
    await expect(page.locator('#fDir option').nth(1)).toHaveText(PAYLOAD);
    expect(dialogos).toBe(0);
  });

  test('valor cru continua selecionável (sel.value bate com o valor da planilha)', async ({ page }) => {
    await loginPainel(page, 'admin');

    const valorAposRender = await page.evaluate((v) => {
      const sel = document.getElementById('fDir') as HTMLSelectElement;
      (globalThis as any).options(sel, [v], 'Todas as diretorias');
      sel.value = v;
      (globalThis as any).options(sel, [v], 'Todas as diretorias');
      return sel.value;
    }, PAYLOAD);

    expect(valorAposRender).toBe(PAYLOAD);
  });
});
