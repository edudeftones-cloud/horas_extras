import { test, expect } from '@playwright/test';
import { loginPainel } from '../helpers/ui';

test.describe('painel', () => {
  test('auditor vê a régua do período e os KPIs', async ({ page }) => {
    await loginPainel(page, 'admin');
    // Período gravado = intervalo real dos lançamentos (6d239e0): fixture vai de 26/08 a 29/08.
    await expect(page.locator('#regua .dia')).toHaveCount(4);
    await expect(page.locator('#k2')).not.toHaveText('—');
  });

  test('gestor escopado enxerga apenas a própria área', async ({ page }) => {
    await loginPainel(page, 'eduardo');
    await expect(page.locator('#k2')).toHaveText('2');
    await expect(page.locator('#rkDir .brow')).toHaveCount(1);
  });

  test('busca na tabela filtra colaboradores', async ({ page }) => {
    await loginPainel(page, 'admin');
    await page.click('nav button[data-pg="p3"]');
    await expect(page.locator('#tb tr')).not.toHaveCount(0);
    await page.fill('#q', 'MARIA EDUARDA');
    await expect(page.locator('#tb')).toContainText('MARIA EDUARDA');
    await expect(page.locator('#tb tr')).toHaveCount(1);
  });

  test('a aba ativa vai para a URL', async ({ page }) => {
    await loginPainel(page, 'admin');
    await page.click('nav button[data-pg="p3"]');
    await expect(page).toHaveURL(/aba=p3/);
  });

  test('barras são proporcionais às horas (não travadas em 2px)', async ({ page }) => {
    await loginPainel(page, 'admin');
    const larguras = await page.$$eval('#rkSup .brow .tk i', (els) =>
      els.map((e) => Math.round(e.getBoundingClientRect().width))
    );
    expect(larguras.length).toBeGreaterThan(1);
    expect(Math.max(...larguras)).toBeGreaterThan(100);
    expect(new Set(larguras).size).toBeGreaterThan(1);
  });

  test('filtro de competência carrega as opções', async ({ page }) => {
    await loginPainel(page, 'admin');
    await expect(page.locator('#fComp option')).not.toHaveCount(0);
    await expect(page.locator('#fComp')).not.toBeDisabled();
  });
});
