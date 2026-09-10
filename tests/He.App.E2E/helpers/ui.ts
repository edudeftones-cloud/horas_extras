import { type Page, expect } from '@playwright/test';

export async function login(page: Page, usuario: string, senha = 'x'): Promise<void> {
  await page.goto('/login.html');
  await page.fill('#usuario', usuario);
  await page.fill('#senha', senha);
  await page.click('#btn');
  await page.waitForURL(/painel\.html|sem-acesso\.html/);
}

export async function loginPainel(page: Page, usuario: string): Promise<void> {
  await login(page, usuario);
  await expect(page).toHaveURL(/painel\.html/);
  await expect(page.locator('#k1')).not.toHaveText('—');
}
