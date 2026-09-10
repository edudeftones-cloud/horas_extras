import { test, expect } from '@playwright/test';
import { login, loginPainel } from '../helpers/ui';

test.describe('administração', () => {
  test('relatório lista gestores e exporta CSV', async ({ page }) => {
    await loginPainel(page, 'admin');
    await page.goto('/admin/relatorio.html');
    await expect(page.locator('#tb tr')).not.toHaveCount(0);
    const [download] = await Promise.all([
      page.waitForEvent('download'),
      page.click('#bt-csv'),
    ]);
    expect(download.suggestedFilename()).toMatch(/relatorio-.*\.csv/);
  });

  test('vínculo abre o dialog com busca', async ({ page }) => {
    await loginPainel(page, 'admin');
    await page.goto('/admin/gestores.html');
    await page.locator('#tb button[data-v]').first().click();
    await expect(page.locator('#drawer')).toHaveAttribute('open', '');
    await expect(page.locator('#q')).toBeVisible();
    await page.click('#fechar');
    await expect(page.locator('#drawer')).not.toHaveAttribute('open', '');
  });

  test('mês de competência gera o nome e sugere o período', async ({ page }) => {
    await loginPainel(page, 'admin');
    await page.goto('/admin/import.html');
    await page.fill('#mes', '2026-10');
    await expect(page.locator('#nome')).toHaveValue('Outubro/2026');
    await expect(page.locator('#inicio')).toHaveValue('2026-09-20');
    await expect(page.locator('#fim')).toHaveValue('2026-10-19');
  });

  test('import lista competências com opção de excluir', async ({ page }) => {
    await loginPainel(page, 'admin');
    await page.goto('/admin/import.html');
    await expect(page.locator('#compsTb tr')).not.toHaveCount(0);
    await expect(page.locator('#compsTb button[data-excluir]').first()).toBeVisible();
  });

  test('gestor não-auditor é barrado de /admin', async ({ page }) => {
    await login(page, 'eduardo');
    await expect(page).toHaveURL(/painel\.html/);
    await page.goto('/admin/index.html');
    await expect(page).toHaveURL(/sem-acesso\.html/);
  });
});
