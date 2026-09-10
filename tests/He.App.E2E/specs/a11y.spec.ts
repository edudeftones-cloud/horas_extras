import { test, expect } from '@playwright/test';
import { login, loginPainel } from '../helpers/ui';
import { violacoesGraves, resumo } from '../helpers/axe';

const paginasAdmin = [
  '/admin/index.html',
  '/admin/import.html',
  '/admin/gestores.html',
  '/admin/relatorio.html',
];

test.describe('acessibilidade (axe)', () => {
  test('login', async ({ page }) => {
    await page.goto('/login.html');
    const v = await violacoesGraves(page);
    expect(v, resumo(v)).toEqual([]);
  });

  test('sem-acesso', async ({ page }) => {
    await login(page, 'ninguem');
    await expect(page).toHaveURL(/sem-acesso\.html/);
    const v = await violacoesGraves(page);
    expect(v, resumo(v)).toEqual([]);
  });

  test('painel + dialog do dia', async ({ page }) => {
    await loginPainel(page, 'admin');
    let v = await violacoesGraves(page);
    expect(v, resumo(v)).toEqual([]);
    await page.locator('#regua .dia[aria-label^="26/08"]').click();
    await expect(page.locator('#diaDlg')).toHaveAttribute('open', '');
    v = await violacoesGraves(page);
    expect(v, resumo(v)).toEqual([]);
  });

  for (const p of paginasAdmin) {
    test(`admin ${p}`, async ({ page }) => {
      await loginPainel(page, 'admin');
      await page.goto(p);
      await expect(page.locator('main')).toBeVisible();
      const v = await violacoesGraves(page);
      expect(v, resumo(v)).toEqual([]);
    });
  }
});
