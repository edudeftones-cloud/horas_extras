# 🧪 Teste E2E V1 — Conceito Completo (Arquivo → Dashboard)

**Objetivo:** Validar fluxo 1: XLSX bruto → dados processados → dashboard carrega automaticamente  
**Tempo estimado:** 2h de setup + testes  
**Output esperado:** Dashboard funcionando em `file://` com dados reais  

---

## 📋 Plano de Teste

### Fase 1: Preparar Ambiente (~30 min)

#### 1.1 Estrutura de Pasta
```bash
mkdir -p C:\temp\V1_Teste\01_arquivos_brutos
mkdir -p C:\temp\V1_Teste\02_processados
mkdir -p C:\temp\V1_Teste\03_historico_competencias
```

#### 1.2 Copiar Arquivo XLSX para Teste
```
Usar um dos 6/8 arquivos que passam no importador fuzzy:
├─ TOTVS RM (aba "Sheet" ou "BASE_GESTOR")
├─ Secullum
├─ Pontomais
└─ Excel manual

Colocar em: C:\temp\V1_Teste\01_arquivos_brutos\teste.xlsx
```

#### 1.3 Preparar Dados Fake (Se não tiver XLSX real)
```javascript
// Criar arquivo: 02_processados/dados_painel.js
const PAINEL_DATA = {
  periodo: "Outubro/2026",
  empresa: "Empresa Teste",
  lancamentos: [
    { chapa: "001", nome: "João Silva", data: "2026-10-01", minutos: 120 },
    { chapa: "002", nome: "Maria Santos", data: "2026-10-01", minutos: 90 },
    { chapa: "001", nome: "João Silva", data: "2026-10-02", minutos: 150 },
    // ... mais 50+ linhas
  ],
  qualidade: {
    total: 150,
    validas: 145,
    quarentena: 5
  }
};
```

---

### Fase 2: Desacoplar Dashboard (~45 min)

#### 2.1 Identificar Arquivo Painel
**Arquivo original:** `src/He.App/wwwroot/painel/painel.js`
**Problema:** Dependência de `/api/resultado`

#### 2.2 Criar Loader Standalone
```javascript
// Criar: src/He.App/wwwroot/painel/standalone-loader.js

(function() {
  const loadLocalData = async () => {
    if (window.location.protocol === 'file://') {
      // Mode: file:// — carregar de pasta local
      try {
        const script = document.createElement('script');
        script.src = './02_processados/dados_painel.js';
        script.onload = () => {
          if (window.PAINEL_DATA) {
            renderizarPainel(window.PAINEL_DATA);
          }
        };
        document.head.appendChild(script);
      } catch (e) {
        console.error('Erro carregando dados locais:', e);
      }
    } else {
      // Mode: servidor — carregar de API
      const resp = await fetch('/api/resultado');
      const data = await resp.json();
      renderizarPainel(data);
    }
  };

  // Iniciar quando DOM estiver pronto
  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', loadLocalData);
  } else {
    loadLocalData();
  }
})();
```

#### 2.3 Criar HTML Standalone
```html
<!-- Criar: C:\temp\V1_Teste\Abrir_Painel.html -->
<!DOCTYPE html>
<html lang="pt-BR">
<head>
  <meta charset="UTF-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>Dashboard Horas Extras — V1 Teste</title>
  <style>
    body { font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Arial; }
    .container { max-width: 1200px; margin: 40px auto; padding: 20px; }
    .card { background: #f5f5f5; padding: 20px; margin: 20px 0; border-radius: 8px; }
  </style>
</head>
<body>
  <div class="container">
    <h1>📊 Dashboard — Horas Extras V1</h1>
    <p>Carregando dados...</p>
    <div id="painel"></div>
  </div>

  <script src="./02_processados/dados_painel.js"></script>
  <script>
    function renderizarPainel(data) {
      const painel = document.getElementById('painel');
      painel.innerHTML = `
        <div class="card">
          <h2>Período: ${data.periodo}</h2>
          <p>Empresa: ${data.empresa}</p>
          <p><strong>Total de lançamentos:</strong> ${data.qualidade.total}</p>
          <p><strong>Válidos:</strong> ${data.qualidade.validas}</p>
          <p><strong>Quarentena:</strong> ${data.qualidade.quarentena}</p>
        </div>

        <div class="card">
          <h3>Top 3 Colaboradores (por minutos)</h3>
          <table border="1" cellpadding="10">
            <tr>
              <th>Chapa</th>
              <th>Nome</th>
              <th>Total Minutos</th>
            </tr>
            ${agruparPorColab(data.lancamentos)
              .sort((a, b) => b.minutos - a.minutos)
              .slice(0, 3)
              .map(c => `<tr><td>${c.chapa}</td><td>${c.nome}</td><td>${c.minutos}</td></tr>`)
              .join('')}
          </table>
        </div>
      `;
    }

    function agruparPorColab(lancamentos) {
      const mapa = {};
      lancamentos.forEach(l => {
        if (!mapa[l.chapa]) {
          mapa[l.chapa] = { chapa: l.chapa, nome: l.nome, minutos: 0 };
        }
        mapa[l.chapa].minutos += l.minutos;
      });
      return Object.values(mapa);
    }

    // Auto-renderizar quando dados carregarem
    if (window.PAINEL_DATA) {
      renderizarPainel(window.PAINEL_DATA);
    }
  </script>
</body>
</html>
```

---

### Fase 3: Testar Fluxo Completo (~45 min)

#### 3.1 Teste 1: Dados Fake
```
1. Abrir: C:\temp\V1_Teste\Abrir_Painel.html no Chrome
2. Verificar: Dashboard carrega os 3 colaboradores top
3. Esperado: ✅ HTML renderiza, dados mostram, sem erros console
```

#### 3.2 Teste 2: XLSX Real (Se disponível)
```
1. Colocar arquivo XLSX em: 01_arquivos_brutos/teste.xlsx
2. Executar motor de conversão (ver Fase 4)
3. Dashboard deve carregar automaticamente
4. Esperado: ✅ Painel mostra dados reais do arquivo
```

#### 3.3 Teste 3: Múltiplos Arquivos
```
1. Colocar 3 XLSX diferentes em 01_arquivos_brutos/
2. Processar cada um
3. Dashboard mostra dados do último arquivo processado
4. Esperado: ✅ Sem conflitos, importação sequencial
```

---

### Fase 4: Motor de Conversão (~20 min, opcional)

#### 4.1 PowerShell Script (Simple)
```powershell
# Criar: C:\temp\V1_Teste\motor_conversao.ps1

param([string]$arquivoXlsx)

# Importar módulo Excel (pode precisar: Install-Module ImportExcel)
$dados = Import-Excel $arquivoXlsx

# Agrupar por colaborador
$agrupado = $dados | Group-Object -Property chapa | ForEach-Object {
  @{
    chapa = $_.Name
    nome = $_.Group[0].nome
    minutos = ($_.Group | Measure-Object -Property minutos -Sum).Sum
  }
}

# Gerar dados_painel.js
$output = @{
  periodo = "Outubro/2026"
  empresa = "Teste"
  lancamentos = $dados
  qualidade = @{
    total = $dados.Count
    validas = $dados.Count
    quarentena = 0
  }
} | ConvertTo-Json

$jsContent = "const PAINEL_DATA = $output;"
$jsContent | Out-File "C:\temp\V1_Teste\02_processados\dados_painel.js" -Encoding UTF8

Write-Host "✅ Dashboard atualizado!"
```

#### 4.2 Teste Motor
```
1. Executar: .\motor_conversao.ps1 -arquivoXlsx ".\01_arquivos_brutos\teste.xlsx"
2. Verificar: 02_processados/dados_painel.js foi criado
3. Abrir Abrir_Painel.html novamente
4. Esperado: ✅ Dashboard agora mostra dados do XLSX
```

---

## ✅ Checklist de Sucesso

### Teste 1: Dados Fake
- [ ] HTML abre sem erros
- [ ] Dados fake aparecem na tabela
- [ ] Console está limpo (sem erros)
- [ ] Browser: Chrome/Edge/Firefox

### Teste 2: XLSX Real
- [ ] Arquivo importado sem erro
- [ ] dados_painel.js criado
- [ ] Dashboard carrega automaticamente
- [ ] Dados do XLSX aparecem corretos

### Teste 3: Fluxo Manual
- [ ] User consegue:
  - Colocar arquivo em pasta
  - Rodar script (ou clicar botão)
  - Abrir dashboard
- [ ] Tempo total < 5 minutos por arquivo

### Teste 4: Validações
- [ ] Sem palavras proibidas em copy
- [ ] Disclaimer legal visible
- [ ] Cores OK para daltonismo (CVD-safe)
- [ ] Mobile funciona (responsive)

---

## 📊 Resultados do Teste

### Se ✅ PASSOU
```
V1 conceito funciona:
- Dashboard standalone viável
- Pasta padrão estrutura clara
- Motor de conversão simples

Próximo: Sprint 1 (12-15h) quando V0 validado
```

### Se ❌ FALHOU
```
Problema: [descrever]
Bloqueador: [sim/não]
Solução: [ajustes necessários]

Próximo: Corrigir antes de testar novamente
```

---

## 🎯 O Que Aprender com Este Teste

1. **Tempo real de processamento** — He.App leva quanto em arquivo real?
2. **Formato dos dados** — dados_painel.js precisa de quais campos?
3. **Validação de XLSX** — importador fuzzy é suficiente? (6/8 = 75%)
4. **UX do fluxo** — é intuitivo para cliente leigo?
5. **Gargalos** — onde é mais lento/manual?

---

**Versão:** 1.0 — Teste de Conceito E2E  
**Status:** Pronto para executar  
**Tempo:** ~2h total  
**Bloqueador:** Nenhum — pode testar agora
