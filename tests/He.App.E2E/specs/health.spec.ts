import { test, expect } from '@playwright/test';

test.describe('saúde', () => {
  test('/health/live responde saudável sem autenticação', async ({ request }) => {
    const r = await request.get('/health/live');
    expect(r.ok()).toBeTruthy();
    const b = await r.json();
    expect(b.status).toBe('Healthy');
  });

  test('/health/ready checa sqlite e ldap', async ({ request }) => {
    const r = await request.get('/health/ready');
    expect(r.ok()).toBeTruthy();
    const b = await r.json();
    expect(b.status).toBe('Healthy');
    const nomes = b.checks.map((c: { nome: string }) => c.nome);
    expect(nomes).toContain('sqlite');
    expect(nomes).toContain('ldap');
  });
});
