import { test, expect } from '@playwright/test';

test.describe('headers de segurança', () => {
  test('CSP estrita e demais headers presentes', async ({ request }) => {
    const r = await request.get('/login.html');
    expect(r.ok()).toBeTruthy();
    const h = r.headers();

    const csp = h['content-security-policy'] ?? '';
    expect(csp).toContain("default-src 'self'");
    expect(csp).toContain("script-src 'self'");
    expect(csp).not.toContain("'unsafe-inline'");
    expect(csp).toContain("frame-ancestors 'none'");
    expect(csp).toContain("object-src 'none'");

    expect(h['x-content-type-options']).toBe('nosniff');
    expect(h['referrer-policy']).toBe('no-referrer');
    expect(h['x-frame-options']).toBeTruthy();
  });
});
