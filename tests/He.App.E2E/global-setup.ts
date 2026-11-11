import { request, type FullConfig, type APIRequestContext } from '@playwright/test';
import { buildFixture, COMPETENCIA, LIDER_ALMO, SID_EDUARDO } from './helpers/fixture';

const BASE = 'http://localhost:5099';

async function esperarApp(): Promise<void> {
  const ctx = await request.newContext();
  for (let i = 0; i < 90; i++) {
    try {
      const r = await ctx.get(`${BASE}/login.html`);
      if (r.ok()) { await ctx.dispose(); return; }
    } catch { /* ainda subindo */ }
    await new Promise((r) => setTimeout(r, 1000));
  }
  await ctx.dispose();
  throw new Error('A aplicação não subiu em 90s.');
}

async function token(ctx: APIRequestContext): Promise<string> {
  const r = await ctx.get('/api/antiforgery');
  return (await r.json()).requestToken as string;
}

export default async function globalSetup(_: FullConfig): Promise<void> {
  await esperarApp();
  const ctx = await request.newContext({ baseURL: BASE });
  const headers = async () => ({ 'X-XSRF-TOKEN': await token(ctx), Origin: BASE });

  // 1) login como auditor (DevLdap)
  let r = await ctx.post('/api/login', { headers: await headers(), data: { usuario: 'admin', senha: 'x' } });
  if (!r.ok()) throw new Error(`login admin falhou: ${r.status()} ${await r.text()}`);

  // 2) importa a fixture (cria a competência ativa)
  const arquivo = await buildFixture();
  r = await ctx.post('/api/admin/import', {
    headers: await headers(),
    multipart: {
      arquivo: {
        name: 'planilha-e2e.xlsx',
        mimeType: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
        buffer: arquivo,
      },
      nome: COMPETENCIA.nome,
      inicio: COMPETENCIA.inicio,
      fim: COMPETENCIA.fim,
    },
  });
  if (!r.ok()) throw new Error(`import falhou: ${r.status()} ${await r.text()}`);
  const imp = await r.json();
  // A resposta agrupa por aba (extras/folha/divergencias); a planilha do E2E só tem EXTRAS.
  const ext = imp.extras ?? {};
  if (!ext.sucesso || ext.secoes !== 2 || ext.lancamentos !== 4 || (ext.erros ?? []).length > 0) {
    throw new Error(`import inesperado: ${JSON.stringify(imp)}`);
  }

  // 3) (re)cria o vínculo do gestor dev "eduardo" ao líder de apenas UMA seção
  await ctx.delete(`/api/admin/vinculos/${encodeURIComponent(SID_EDUARDO)}`, { headers: await headers() });
  r = await ctx.post('/api/admin/vinculos', {
    headers: await headers(),
    data: { sid: SID_EDUARDO, sam: 'eduardo', displayName: 'Eduardo DEV', normNome: LIDER_ALMO },
  });
  if (!r.ok()) throw new Error(`vínculo falhou: ${r.status()} ${await r.text()}`);

  await ctx.dispose();
}
