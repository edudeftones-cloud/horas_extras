import AxeBuilder from '@axe-core/playwright';
import { type Page } from '@playwright/test';

export async function violacoesGraves(page: Page) {
  const { violations } = await new AxeBuilder({ page }).analyze();
  return violations.filter((v) => v.impact === 'serious' || v.impact === 'critical');
}

export function resumo(violations: { id: string; impact?: string | null; nodes: unknown[] }[]): string {
  return violations.map((v) => `${v.id} (${v.impact}) x${v.nodes.length}`).join(', ');
}
