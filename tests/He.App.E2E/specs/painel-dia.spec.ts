import { test, expect } from '@playwright/test';
import { loginPainel } from '../helpers/ui';

test.describe('painel do dia', () => {
  test('clicar num dia abre o dialog com os colaboradores', async ({ page }) => {
    await loginPainel(page, 'admin');
    await page.locator('#regua .dia[aria-label^="26/08"]').click();
    await expect(page.locator('#diaDlg')).toHaveAttribute('open', '');
    await expect(page.locator('#diaTitulo')).toHaveText('26/08/2026');
    await expect(page.locator('#diaTb tr')).toHaveCount(2);
    await expect(page).toHaveURL(/dia=26(%2F|\/)08/);
  });

  test('navegação prev/next e fechar com Esc', async ({ page }) => {
    await loginPainel(page, 'admin');
    await page.locator('#regua .dia[aria-label^="26/08"]').click();
    await page.click('#diaNext');
    await expect(page.locator('#diaTitulo')).toHaveText('27/08/2026');
    await page.click('#diaPrev');
    await expect(page.locator('#diaTitulo')).toHaveText('26/08/2026');
    await page.keyboard.press('Escape');
    await expect(page.locator('#diaDlg')).not.toHaveAttribute('open', '');
  });

  test('dia sem dados mostra estado vazio', async ({ page }) => {
    await loginPainel(page, 'admin');
    // 28/08 está dentro do período (26/08 a 29/08) e não tem lançamento na fixture.
    await page.locator('#regua .dia[aria-label^="28/08"]').click();
    await expect(page.locator('#diaCmp')).toContainText('Sem horas extras');
  });

  test('respeita o filtro ativo', async ({ page }) => {
    await loginPainel(page, 'admin');
    await page.selectOption('#fSup', 'MARIA APARECIDA SOUZA');
    await page.locator('#regua .dia[aria-label^="26/08"]').click();
    await expect(page.locator('#diaCmp')).toContainText('Sem horas extras');
  });

  test('clicar num colaborador abre o detalhamento por data', async ({ page }) => {
    await loginPainel(page, 'admin');
    await page.locator('#regua .dia[aria-label^="26/08"]').click();
    await page.locator('#diaTb tr').first().click();
    await expect(page.locator('#diaDlg')).not.toHaveAttribute('open', '');
    await expect(page.locator('#detCard')).toBeVisible();
  });
});
