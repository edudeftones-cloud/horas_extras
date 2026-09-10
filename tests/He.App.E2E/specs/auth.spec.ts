import { test, expect } from '@playwright/test';
import { login } from '../helpers/ui';

test.describe('autenticação', () => {
  test('campos vazios mostram mensagem', async ({ page }) => {
    await page.goto('/login.html');
    await page.click('#btn');
    await expect(page.locator('#erro')).toContainText('Informe usuário e senha.');
  });

  test('auditor vê o link de Administração', async ({ page }) => {
    await login(page, 'admin');
    await expect(page).toHaveURL(/painel\.html/);
    await expect(page.locator('#me a', { hasText: 'Administração' })).toBeVisible();
  });

  test('gestor vinculado vê área escopada e sem link de admin', async ({ page }) => {
    await login(page, 'eduardo');
    await expect(page).toHaveURL(/painel\.html/);
    await expect(page.locator('#me')).toContainText('Supervisão');
    await expect(page.locator('#me a')).toHaveCount(0);
  });

  test('usuário sem vínculo vai para sem-acesso', async ({ page }) => {
    await login(page, 'ninguem');
    await expect(page).toHaveURL(/sem-acesso\.html/);
    await expect(page.locator('.auth-msg')).toHaveText('Acesso não liberado');
  });
});
