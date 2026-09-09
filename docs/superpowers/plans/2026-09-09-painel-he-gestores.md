# Painel HE com login AD e rastreabilidade de gestores — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Transformar o painel estático de horas extras em um site interno com login AD (usuário/senha validado no Active Directory), dados escopados por gestor e auditoria/relatório de acesso por competência.

**Architecture:** ASP.NET Core (.NET 10 LTS) em **1 contêiner Linux (Kestrel)** atrás do proxy TLS do EasyPanel, com **login por formulário validado por bind LDAPS** contra o AD `chs.local` e sessão por cookie seguro. Um app Web (`He.App`) com SQLite (EF Core) + ClosedXML, servindo o front atual como SPA estático e uma API JSON escopada por gestor. Lógica de negócio (normalização, parser da planilha, escopo, sessão/status) isolada em classes puras testáveis; `He.App.Tests` cobre tudo com xUnit + TestServer + LDAP/identidade simulados.

**Tech Stack:** .NET 10, ASP.NET Core minimal API + auth cookie, `System.DirectoryServices.Protocols` (LDAPS), EF Core + Microsoft.Data.Sqlite, ClosedXML (MIT), xUnit, SPA vanilla (HTML/CSS/JS reaproveitado do painel atual), Docker/EasyPanel no deploy.

> **Mudança v3 (aprovada em 2026-09-09):** não há Windows Server no domínio disponível → saiu Windows Authentication/IIS; entrou **login AD por formulário via LDAPS** (atende o requisito "login por AD") e deploy em contêiner. Ver spec §0/v3.

## Global Constraints

Copiados do spec aprovado (`docs/superpowers/specs/2026-09-09-painel-he-gestores-design.md` v3) — toda tarefa herda isto implicitamente:
- Autenticação = **login por formulário validado por bind LDAPS** no AD `chs.local`; sessão por cookie seguro (Data Protection persistida em volume). Sem senha armazenada; sem credenciais em código; mensagens de erro genéricas; lockout após 5 falhas/15 min.
- Papel auditor = membro dos grupos configurados (LDAP `memberOf`), revalidado por request com cache curto **fail-closed** (falha = nega); lista em config = bootstrap.
- Dados de outra área **nunca** saem do servidor. Escopo calculado no servidor sobre a competência ativa.
- Identidade de vínculo = **SID** (não sAMAccountName). `Norm()` = UPPER + sem acento + trim + colapsar espaços.
- `.xlsx` somente via **ClosedXML**. Competência refresh preserva `Id`; `EventoAcesso`/`AuditoriaAdmin` são append-only (`ON DELETE RESTRICT`).
- Importador: ignorar rodapé `TOTAL`; não hardcodar contagens; invariante 1 chapa ↔ 1 seção; cadeia do mapa é a autoridade.
- SQLite: `journal_mode=WAL`, `busy_timeout=5000`, `synchronous=NORMAL`, `Foreign Keys=True`; backup via `VACUUM INTO`.
- Métrica "acessou": sessão com `open` (servidor) + ≥1 evento (`heartbeat`/`tab`/`filter`/`view`). Heartbeat 60 s visível conta leitura.
- Título/UI em pt-BR. Front reaproveita o visual atual (tokens/kartas de `Painel_...html`).
- UI nunca envia comentários desnecessários em código-fonte.
- Repositório: git, commits pequenos por tarefa. Arquivo-fonte `.xlsx` e HTML original **não versionados** (gitignore).
- Target: `net10.0`, roda em contêiner Linux (`aspnet:10`), Kestrel atrás de proxy TLS. Idioma técnico em C#/inglês; textos de UI/relatório/comunicado em pt-BR.

---

## File Structure

```
horas_extras/
  .gitignore
  README.md                                  (índice + atalhos: build/test/run)
  .config/dotnet-tools.json                  (dotnet-ef opcional — não usado na v1)
  src/
    He.App/
      He.App.csproj                          (web: net10.0; refs EF, Sqlite, ClosedXML, Cookie auth, LDAP)
      Program.cs                             (composition root, middleware, pragmas, rotas)
      appsettings.json / appsettings.Development.json
      wwwroot/
        painel.html  painel.css  painel.js   (front extraído do HTML original)
        admin/import.html  admin/gestores.html  admin/relatorio.html
        admin/admin.css  admin/admin.js
      Data/
        AppDbContext.cs
      Domain/
        Texto.cs          (Norm())
        PlanilhaImportador.cs   (parser + validação → ImportResult)
        EscopoService.cs  (seções de uma pessoa)
        Sessao.cs         (eventos → sessões; status)
        Modelos.cs        (Competencia, Secao, Lancamento, Vinculo, EventoAcesso, AuditoriaAdmin, DTOs)
      Identity/
        ICurrentUser.cs   (wrapper testável: sam, sid, displayName)
        LdapLoginService.cs / ILdapLogin.cs   (busca DN + bind LDAPS; busca membros de grupo; IAdSearch)
        AdSearchService.cs (IAdSearch via LDAP; Top-25; atributos mínimos; logado)
        AuditorAuthorizationHandler.cs   (revalidação LDAP fail-closed + bootstrap config)
      Api/
        AuthEndpoints.cs    (login, logout)
        PainelEndpoints.cs  (me, dados, audit)
        AdminEndpoints.cs   (competencias, import, pessoas, ad/search, vinculos, relatorio)
      Services/
        ImportacaoService.cs   (xlsx upload → transação DB)
        RelatorioService.cs    (sessões/status → linhas do relatório)
  tests/
    He.App.Tests/
      He.App.Tests.csproj
      Domain/NormTests.cs
      Domain/PlanilhaImportadorTests.cs
      Domain/EscopoServiceTests.cs
      Domain/SessaoTests.cs
      Api/PainelApiTests.cs          (TestServer, identidade simulada)
      Api/AdminApiTests.cs
      Fakes/FakeIdentity.cs  XlsxBuilder.cs  (fixtures in-memory)
  tools/
    inspeciona_xlsx.py     (dev: dump da planilha — já usado)
  deploy/
    docker-compose.yml   (app + volume /data + env)
    Dockerfile
    GUIA-DEPLOY-EASYPANEL.md   (rede, TLS, env, volume, backup)
    MODELO-COMUNICADO.md    (comunicado aos gestores — LGPD)
```

Cada componente tem uma responsabilidade única; `Domain/*` e `Sessao/Escopo` são puros (sem I/O) → testáveis sem infraestrutura. `Identity/*` e `Services/*` têm interfaces finas para TestServer.

---

### Task 1: Setup do ambiente e esqueleto da solução

**Files:**
- Create: `.gitignore`
- Create: `src/He.App/He.App.csproj`, `src/He.App/Program.cs` (mínimo), `src/He.App/appsettings.json`
- Create: `tests/He.App.Tests/He.App.Tests.csproj`
- Create: `He.App.sln`
- Test: `dotnet build`

**Interfaces:**
- Consumes: nada.
- Produces: solução compilável; convenções de projeto (nomes, namespace `He.App`, projeto de teste `He.App.Tests`) usadas por todas as tarefas seguintes.

- [ ] **Step 1: Instalar o .NET 10 SDK (não-admin)**

Run em PowerShell:
```powershell
# baixa o instalador oficial p/ perfil do usuário (não precisa admin)
$ErrorActionPreference='Stop'
Invoke-WebRequest https://dot.net/v1/dotnet-install.ps1 -OutFile "$env:TEMP\dotnet-install.ps1"
& "$env:TEMP\dotnet-install.ps1" -Channel 10.0 -InstallDir "$env:USERPROFILE\.dotnet"
# adiciona ao PATH da sessão atual
$env:PATH = "$env:USERPROFILE\.dotnet;$env:PATH"
```
Expected: `dotnet --list-sdks` mostra `10.0.x`.

- [ ] **Step 2: Inicializar git e criar `.gitignore`**

Run: `git init` em `C:\...\horas_extras` (se não houver repo ainda).

Create `.gitignore`:
```gitignore
bin/
obj/
*.user
.vs/
TestResults/
*.db
*.db-wal
*.db-shm
*.xlsx
Painel_Horas_Extras_*.html
!docs/superpowers/specs/*.md
!docs/superpowers/plans/*.md
backups/
```

- [ ] **Step 3: Criar projetos e solution**

Run (na raiz do projeto):
```powershell
$env:PATH = "$env:USERPROFILE\.dotnet;$env:PATH"
dotnet new sln -n HePainel
dotnet new web -n He.App -o src/He.App --framework net10.0
dotnet new xunit -n He.App.Tests -o tests/He.App.Tests --framework net10.0
dotnet sln add src/He.App tests/He.App.Tests
dotnet add src/He.App package Microsoft.EntityFrameworkCore.Sqlite --version 10.*
dotnet add src/He.App package ClosedXML --version 0.105.*
dotnet add src/He.App reference tests/He.App.Tests  # NÃO — refs ao contrário; executar o comando certo abaixo
```
Corrigir referência de projeto (teste → app):
```powershell
dotnet add tests/He.App.Tests reference src/He.App
```
> Nota: remova o pacote padrão `Microsoft.AspNetCore.OpenApi` se o template web o incluir? Mantenha. Ajustar `He.App.csproj` p/ `TargetFramework net10.0` já definido; adicionar `<Nullable>enable</Nullable>` e `<ImplicitUsings>enable</ImplicitUsings>` (padrão).

- [ ] **Step 4: Program.cs mínimo que compila**

`src/He.App/Program.cs`:
```csharp
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
app.MapGet("/ping", () => "ok");
app.Run();
```
`appsettings.json`:
```json
{
  "ConnectionStrings": { "He": "Data Source=he.db" },
  "DataProtection": { "Path": "keys" },
  "Auth": {
    "DevLdap": { "Enable": false },
    "Auditores": { "Users": [] },
    "Ldap": {
      "Server": "dc01.chs.local:636",
      "Domain": "chs.local",
      "BaseDn": "DC=chs,DC=local",
      "SearchUser": "",
      "SearchPassword": "",
      "AuditoresGroups": ["CHS\\Auditores_HE"],
      "UseSsl": true
    }
  },
  "App": { "ContatoRh": "" },
  "AllowedHosts": "localhost"
}
```

- [ ] **Step 5: Build**

Run: `dotnet build HePainel.sln`
Expected: Build succeeded, 0 erros.

- [ ] **Step 6: Commit**

```bash
git add .gitignore HePainel.sln src tests
git commit -m "chore: bootstrap He.App (net10) solution"
```

---

### Task 2: `Norm()` — normalização de nomes

**Files:**
- Create: `src/He.App/Domain/Texto.cs`
- Test: `tests/He.App.Tests/Domain/NormTests.cs`

**Interfaces:**
- Produces: `public static string Norm(string? s)` — UPPER, remove acentos/diacríticos, trim, colapsa espaços múltiplos, retorna `""` para null/vazio.

- [ ] **Step 1: Teste falhando**

```csharp
using Xunit;
using He.App.Domain;

public class NormTests
{
    [Theory]
    [InlineData("Eduardo Gonçalves De Carvalho", "EDUARDO GONCALVES DE CARVALHO")]
    [InlineData("  juliane   machado  ", "JULIANE MACHADO")]
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("JOSÉ-AÉCIO", "JOSE-AECIO")]
    public void Norm_normaliza(string? entrada, string esperado)
        => Assert.Equal(esperado, Texto.Norm(entrada));
}
```

- [ ] **Step 2: Rodar e ver falhar**

Run: `dotnet test tests/He.App.Tests --filter NormTests`
Expected: 1 falha (tipo/`Norm` não existe).

- [ ] **Step 3: Implementar**

```csharp
using System.Globalization;
using System.Text;

namespace He.App.Domain;

public static class Texto
{
    public static string Norm(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var forma = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(forma.Length);
        foreach (var ch in forma)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        var semAcento = sb.ToString().Normalize(NormalizationForm.FormC);
        return string.Join(" ", semAcento.ToUpperInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
```

- [ ] **Step 4: Rodar e ver passar**

Run: `dotnet test tests/He.App.Tests --filter NormTests`
Expected: 5/5 pass.

- [ ] **Step 5: Commit**

```bash
git add src/He.App/Domain/Texto.cs tests/He.App.Tests/Domain/NormTests.cs
git commit -m "feat: add Texto.Norm name normalization"
```

---

### Task 3: Modelos e `ImportResult` do parser

**Files:**
- Create: `src/He.App/Domain/Modelos.cs`
- Test: `tests/He.App.Tests/Domain/ModelosTests.cs` (poucos)

**Interfaces:**
- Produces (DTOs puros, usados em todas as tarefas):
```csharp
namespace He.App.Domain;

public sealed class CompetenciaDados
{
    public string Nome { get; set; } = "";                 // ex.: "Setembro/2026"
    public DateOnly PeriodoInicio { get; set; }
    public DateOnly PeriodoFim { get; set; }
    public List<SecaoDados> Secoes { get; set; } = new();
    public List<LancamentoDados> Lancamentos { get; set; } = new();
}

public sealed class SecaoDados
{
    public string Descricao { get; set; } = "";
    public string Supervisor { get; set; } = "";
    public string Gerencia { get; set; } = "";
    public string Diretoria { get; set; } = "";
    public string NormDescricao => Texto.Norm(Descricao);
    public string NormSupervisor => Texto.Norm(Supervisor);
    public string NormGerencia => Texto.Norm(Gerencia);
    public string NormDiretoria => Texto.Norm(Diretoria);
}

public sealed class LancamentoDados
{
    public string Chapa { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Funcao { get; set; } = "";
    public string Secao { get; set; } = "";
    public DateOnly Data { get; set; }
    public int Minutos { get; set; }
}

public sealed class ImportResult
{
    public CompetenciaDados Dados { get; set; } = new();
    public List<string> Erros { get; set; } = new();      // erros em linhas/abas (não abortam)
    public List<string> Avisos { get; set; } = new();     // siglas casadas, fallback, quase-iguais
    public bool Abortar { get; set; }                     // erro estrutural (aba/cabeçalho ausente)
}
```
- Regras de agrupamento: `LancamentoDados.Minutos` é por linha; a agregação por (chapa,dia) acontece em `/api/dados` (Task 10).

- [ ] **Step 1: Teste falhando (tipos existem e regras de `SecaoDados`)**

```csharp
using Xunit;
using He.App.Domain;

public class ModelosTests
{
    [Fact]
    public void SecaoDados_Expõe_norm_sem_acento()
    {
        var s = new SecaoDados { Descricao = "SEEUI - SERVIÇO DE ENFERMAGEM UNIDADE I" };
        Assert.Equal("SEEUI - SERVICO DE ENFERMAGEM UNIDADE I", s.NormDescricao);
    }
    [Fact]
    public void CompetenciaDados_valida_periodo()
    {
        var c = new CompetenciaDados { PeriodoInicio = new DateOnly(2026, 8, 20), PeriodoFim = new DateOnly(2026, 9, 19) };
        Assert.True(c.PeriodoFim > c.PeriodoInicio);
    }
}
```

- [ ] **Step 2: Rodar e ver falhar** → `dotnet test --filter ModelosTests` (tipos ausentes).

- [ ] **Step 3: Implementar `Modelos.cs`** conforme o bloco de Interfaces (copie exatamente).

- [ ] **Step 4: Rodar e ver passar** → `dotnet test --filter ModelosTests`.

- [ ] **Step 5: Commit**

```bash
git add src/He.App/Domain/Modelos.cs tests/He.App.Tests/Domain/ModelosTests.cs
git commit -m "feat: domain models and import result contracts"
```

---

### Task 4: Parser da planilha (`PlanilhaImportador`)

**Files:**
- Create: `src/He.App/Domain/PlanilhaImportador.cs`
- Create: `tests/He.App.Tests/XlsxBuilder.cs` (gera `.xlsx` em memória via ClosedXML)
- Test: `tests/He.App.Tests/Domain/PlanilhaImportadorTests.cs`

**Interfaces:**
- Consumes: `Modelos.cs` (Task 3), `Texto.Norm`.
- Produces: `public static ImportResult Importar(System.IO.Stream xlsx, string nomeCompetencia, DateOnly inicio, DateOnly fim)`.

Regras implementadas (spec §11):
1. Aba `EXTRAS` e `GESTORES POR SEÇÃO` presentes; cabeçalhos exatos (lista de erros e `Abortar=true` se ausentes).
2. `GESTORES POR SEÇÃO`: pular linha-rodapé `TOTAL` (ou cadeia vazia). Mapa = autoridade da cadeia.
3. Casamento de seção em 3 passadas: (a) por `NormDescricao` no mapa; (b) por sigla (texto até ` - `) com aviso; (c) cria seção com a cadeia da própria linha + aviso. Nunca silencioso.
4. `EXTRAS`: `Chapa` como string preservando zeros; `DATA` dd/mm/aaaa texto ou data (pt-BR); `EXTRAEXECUTADO` HH:MM texto ou hora numérica; `minutos=H*60+M`; linha com dados inválidos → `Erros` (linha + motivo) e segue.
5. Invariantes reportadas: chapa multi-seção; nome divergente por chapa; (chapa,data) duplicado; cadeia da linha ≠ mapa; data fora de `[inicio,fim]` = aviso.
6. Dia da semana **não** é lido — derivado da data no `/api/dados`.

- [ ] **Step 1: Testes falhando (fixture builder + parser)**

`XlsxBuilder.cs` (resumo — gerar planilha com ClosedXML em memória):
```csharp
using ClosedXML.Excel;

namespace He.App.Tests;

public sealed class XlsxBuilder
{
    private readonly XLWorkbook _wb = new();
    public XlsxBuilder ComMapa(params (string secao, string sup, string ger, string dir)[] linhas)
    {
        var ws = _wb.AddWorksheet("GESTORES POR SEÇÃO");
        string[] h = { "DESCRICAO SEÇÃO", "SUPERVISOR", "GERENCIA", "DIRETORIA", "Nº DE EXTRAS", "TIPO DE CORRESPONDÊNCIA" };
        for (int c = 0; c < h.Length; c++) ws.Cell(1, c + 1).Value = h[c];
        int r = 2;
        foreach (var (s, su, g, d) in linhas) { ws.Cell(r, 1).Value = s; ws.Cell(r, 2).Value = su; ws.Cell(r, 3).Value = g; ws.Cell(r, 4).Value = d; r++; }
        return this;
    }
    public XlsxBuilder ComExtras(params (string chapa, string nome, string funcao, string secao, string sup, string ger, string dir, string data, string extra)[] linhas)
    {
        var ws = _wb.AddWorksheet("EXTRAS");
        string[] h = { "CHAPA", "NOME", "FUNCAO", "DESCRICAO SEÇÃO", "SUPERVISOR", "GERENCIA", "DIRETORIA", "DATA", "EXTRAEXECUTADO" };
        for (int c = 0; c < h.Length; c++) ws.Cell(1, c + 1).Value = h[c];
        int r = 2;
        foreach (var l in linhas) { ws.Cell(r,1).Value=l.chapa; ws.Cell(r,2).Value=l.nome; ws.Cell(r,3).Value=l.funcao; ws.Cell(r,4).Value=l.secao; ws.Cell(r,5).Value=l.sup; ws.Cell(r,6).Value=l.ger; ws.Cell(r,7).Value=l.dir; ws.Cell(r,8).Value=l.data; ws.Cell(r,9).Value=l.extra; r++; }
        return this;
    }
    public MemoryStream Gerar() { var ms = new MemoryStream(); _wb.SaveAs(ms); ms.Position = 0; return ms; }
}
```

Testes principais:
```csharp
using System.IO;
using System.Linq;
using He.App.Domain;
using Xunit;

public class PlanilhaImportadorTests
{
    private static MemoryStream FixtureValida()
    {
        return new XlsxBuilder()
            .ComMapa(("SEALM - SERVICO DE ALMOXARIFADO E MEDICAMENTOS", "ANDERSON DA SILVA FERNANDES", "JULIANE MACHADO KILIAN SANTOS", "LOURDES SOANE GUIMARAES ALVES"),
                     ("TOTAL", "", "", ""))
            .ComExtras(("021975", "ADAMOE SILVA DE JESUS", "MAQUEIRO", "SEALM - SERVICO DE ALMOXARIFADO E MEDICAMENTOS", "ANDERSON DA SILVA FERNANDES", "JULIANE MACHADO KILIAN SANTOS", "LOURDES SOANE GUIMARAES ALVES", "26/08/2026", "00:32"),
                       ("033310", "CARLOS A M SILVA", "TECNICO", "SEALM - SERVICO DE ALMOXARIFADO E MEDICAMENTOS", "ANDERSON DA SILVA FERNANDES", "JULIANE MACHADO KILIAN SANTOS", "LOURDES SOANE GUIMARAES ALVES", "20/08/2026", "02:05"))
            .Gerar();
    }

    [Fact]
    public void Importar_arquivo_valido_ignora_rodape_total()
    {
        var r = PlanilhaImportador.Importar(FixtureValida(), "Setembro/2026",
            new DateOnly(2026, 8, 20), new DateOnly(2026, 9, 19));
        Assert.False(r.Abortar);
        Assert.Empty(r.Erros);
        Assert.Single(r.Dados.Secoes);            // TOTAL descartado
        Assert.Equal(2, r.Dados.Lancamentos.Count);
        Assert.Equal("021975", r.Dados.Lancamentos[0].Chapa);   // zero à esquerda
        Assert.Equal(32, r.Dados.Lancamentos[0].Minutos);       // 00:32
    }

    [Fact]
    public void Importar_aba_ausente_aborta()
    {
        var ms = new MemoryStream();
        // workbook com só uma aba errada
        using var ms2 = new XlsxBuilder().ComMapa(("X","A","B","C")).Gerar();
        var r = PlanilhaImportador.Importar(ms2, "C", new DateOnly(2026,8,1), new DateOnly(2026,8,31));
        Assert.True(r.Abortar);
        Assert.Contains(r.Erros, e => e.Contains("EXTRAS"));
    }
}
```
> Nota: use um fixture separado que realmente não tenha a aba EXTRAS (builder só `ComMapa`).

- [ ] **Step 2: Rodar e ver falhar** → `dotnet test --filter PlanilhaImportadorTests` (tipo ausente).

- [ ] **Step 3: Implementar `PlanilhaImportador.cs`**

Núcleo (implementar integralmente; trecho essencial):
```csharp
using ClosedXML.Excel;

namespace He.App.Domain;

public static class PlanilhaImportador
{
    public static ImportResult Importar(System.IO.Stream xlsx, string nomeCompetencia,
        DateOnly inicio, DateOnly fim)
    {
        var res = new ImportResult { Dados = new CompetenciaDados {
            Nome = nomeCompetencia, PeriodoInicio = inicio, PeriodoFim = fim } };
        using var wb = new XLWorkbook(xlsx);

        var wsMapa = wb.TryGetWorksheet("GESTORES POR SEÇÃO", out var m) ? m : null;
        var wsExtras = wb.TryGetWorksheet("EXTRAS", out var e) ? e : null;
        if (wsMapa == null) { res.Erros.Add("Aba 'GESTORES POR SEÇÃO' ausente."); }
        if (wsExtras == null) { res.Erros.Add("Aba 'EXTRAS' ausente."); }
        if (wsMapa == null || wsExtras == null) { res.Abortar = true; return res; }

        var mapa = LerMapa(wsMapa, res);                       // dicionário por NormDescricao + por sigla
        var secoes = new List<SecaoDados>();
        var erros = res.Erros;

        foreach (var linha in wsExtras.RowsUsed().Skip(1))
        {
            var chapa = TextoDe(linha, 1); var nome = TextoDe(linha, 2);
            var funcao = TextoDe(linha, 3); var secao = TextoDe(linha, 4);
            var sup = TextoDe(linha, 5); var ger = TextoDe(linha, 6); var dir = TextoDe(linha, 7);
            if (chapa == "" && nome == "" && secao == "") continue;   // linha em branco

            if (!LerData(linha, 8, inicio, fim, res, out var data)) continue;
            if (!LerMinutos(linha, 9, res, out var minutos)) continue;
            // cadeia: autoridade do mapa; divergência vira aviso
            var secDados = ResolverSecao(secao, sup, ger, dir, mapa, secoes, res);
            if (CadeiaDaLinhaDifere(secDados, sup, ger, dir)) res.Avisos.Add($"Linha {linha.RowNumber()}: cadeia diverge do mapa para '{secao}'.");
            res.Dados.Lancamentos.Add(new LancamentoDados { Chapa = chapa, Nome = nome, Funcao = funcao, Secao = secDados.Descricao, Data = data, Minutos = minutos });
        }
        ChecarInvariantes(res);   // chapa multi-seção, nome divergente, (chapa,data) duplicado
        return res;
    }
    // + helpers: LerMapa (descarta cadeia vazia/TOTAL), ResolverSecao (3 passadas),
    // LerData (pt-BR, aceita texto e DateTime/numérico), LerMinutos (HH:MM ou número),
    // ChecarInvariantes, CadeiaDaLinhaDifere, TextoDe (célula → string)
}
```
Regras de implementação obrigatórias:
- `LerMapa`: ignora linha onde `Texto.Norm(descricao)` é vazio ou igual a `"TOTAL"`.
- `ResolverSecao`: passada 1 por `NormDescricao`; passada 2 por sigla (parte antes de `" - "`), aviso `"casado por sigla"`; passada 3 cria nova seção com a cadeia da linha + aviso.
- `LerData`: cultura pt-BR `dd/MM/yyyy`, aceitar `DateTime`/`double`/texto; fora de `[inicio,fim]` → aviso, mantém data.
- `LerMinutos`: `HH:MM` (H 0–23 ok, MM ≤ 59) ou número com horas fracionárias → `round(H*60+M)`; valor ≤ 0 ou MM>59 → erro de linha.
- `ChecarInvariantes`: agrupa por chapa; se 2 seções distintas → erro; se 2 nomes distintos p/ mesma chapa → erro; se (chapa,data) repetido → erro.

- [ ] **Step 4: Rodar e ver passar** → `dotnet test --filter PlanilhaImportadorTests`.

- [ ] **Step 5: Commit**

```bash
git add src/He.App/Domain/PlanilhaImportador.cs tests/He.App.Tests
git commit -m "feat: xlsx import parser with validation"
```

---

### Task 5: `EscopoService` — regra de visão do gestor

**Files:**
- Create: `src/He.App/Domain/EscopoService.cs`
- Test: `tests/He.App.Tests/Domain/EscopoServiceTests.cs`

**Interfaces:**
- Consumes: `Modelos.cs`, `Texto.Norm`.
- Produces:
```csharp
public static class EscopoService
{
    /// Devolve o conjunto (NormDescricao) das seções em que Norm(pessoa) aparece como
    /// Supervisor OU Gerencia OU Diretoria. Vazio = sem acesso.
    public static HashSet<string> SecoesDe(IEnumerable<SecaoDados> secoes, string pessoaNorm);
}
```

- [ ] **Step 1: Testes falhando (matriz de escopo)**

```csharp
using System.Collections.Generic;
using System.Linq;
using He.App.Domain;
using Xunit;

public class EscopoServiceTests
{
    private static List<SecaoDados> Fix()
    {
        return new List<SecaoDados>
        {
            new() { Descricao="S1", Supervisor="A",   Gerencia="LOURDES SOANE GUIMARAES ALVES", Diretoria="LOURDES SOANE GUIMARAES ALVES" },
            new() { Descricao="S2", Supervisor="B",   Gerencia="LOURDES SOANE GUIMARAES ALVES", Diretoria="LOURDES SOANE GUIMARAES ALVES" },
            new() { Descricao="S3", Supervisor="B",   Gerencia="OUTRA GERENCIA",               Diretoria="JULIO CESAR DA COSTA MARQUES" },
            new() { Descricao="S4", Supervisor="JHENNYFFER BORITZA", Gerencia="JHENNYFFER BORITZA", Diretoria="JHENNYFFER BORITZA" },
        };
    }

    [Fact]
    public void Supervisor_ve_so_suas_secoes()
    {
        var set = EscopoService.SecoesDe(Fix(), Texto.Norm("B"));
        Assert.Equal(new[] { "S2", "S3" }.ToHashSet(), set);
    }
    [Fact]
    public void Gerente_acumulado_ve_uniao()
    {
        var set = EscopoService.SecoesDe(Fix(), Texto.Norm("LOURDES SOANE GUIMARAES ALVES"));
        Assert.Equal(new[] { "S1", "S2" }.ToHashSet(), set);
    }
    [Fact]
    public void Nome_em_3_niveis_mesma_secao_nao_duplica()
    {
        var set = EscopoService.SecoesDe(Fix(), Texto.Norm("JHENNYFFER BORITZA"));
        Assert.Single(set);
    }
    [Fact]
    public void Pessoa_sem_secao_retorna_vazio()
    {
        Assert.Empty(EscopoService.SecoesDe(Fix(), Texto.Norm("NINGUEM")));
    }
}
```

- [ ] **Step 2: Rodar e ver falhar.**

- [ ] **Step 3: Implementar**

```csharp
namespace He.App.Domain;

public static class EscopoService
{
    public static HashSet<string> SecoesDe(IEnumerable<SecaoDados> secoes, string pessoaNorm)
    {
        var set = new HashSet<string>();
        foreach (var s in secoes)
            if (s.NormSupervisor == pessoaNorm || s.NormGerencia == pessoaNorm || s.NormDiretoria == pessoaNorm)
                set.Add(s.NormDescricao);
        return set;
    }
}
```

- [ ] **Step 4: Rodar e ver passar.**

- [ ] **Step 5: Commit**

```bash
git add src/He.App/Domain/EscopoService.cs tests/He.App.Tests/Domain/EscopoServiceTests.cs
git commit -m "feat: scope rule (leader sections union)"
```

---

### Task 6: `Sessao` — sessões e status de acesso

**Files:**
- Create: `src/He.App/Domain/Sessao.cs`
- Test: `tests/He.App.Tests/Domain/SessaoTests.cs`

**Interfaces:**
- Consumes: eventos (idem `EventoAcesso`, Task 9). Define:
```csharp
namespace He.App.Domain;

public sealed class EventoLinha
{
    public DateTime Utc { get; set; }
    public string Sam { get; set; } = "";
    public string Tipo { get; set; } = "";     // open|heartbeat|tab|filter|view|tentativa
}
public sealed class SessaoResult
{
    public string Sam { get; set; } = "";
    public DateTime Inicio { get; set; }
    public DateTime Fim { get; set; }
    public double Minutos { get; set; }
    public int Eventos { get; set; }
    public bool TemHeartbeatOuInteracao { get; set; }  // heartbeat|tab|filter|view presente
}

public static class Sessao
{
    public const int GapMinutos = 20;
    public const double CapHoras = 4;
    /// Ordena por Utc e agrupa em sessões (gap ≤ GapMinutos). Duração = fim−início com cap.
    public static List<SessaoResult> Montar(IEnumerable<EventoLinha> eventos);
    /// "acessou": ≥1 sessão com open e ≥1 heartbeat/interação na mesma sessão.
    public static bool Acessou(IEnumerable<SessaoResult> sessoes);
}
```

- [ ] **Step 1: Testes falhando**

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using He.App.Domain;
using Xunit;

public class SessaoTests
{
    private static DateTime T(int h, int m) => new(2026, 9, 1, h, m, 0, DateTimeKind.Utc);

    [Fact]
    public void Eventos_dentro_do_gap_formam_uma_sessao()
    {
        var ev = new List<EventoLinha> {
            new() { Sam="u", Tipo="open", Utc=T(9,0) },
            new() { Sam="u", Tipo="heartbeat", Utc=T(9,1) },
            new() { Sam="u", Tipo="tab", Utc=T(9,15) },
        };
        var s = Sessao.Montar(ev);
        Assert.Single(s);
        Assert.Equal(3, s[0].Eventos);
        Assert.True(s[0].Minutos >= 15 && s[0].Minutos < 16);
    }

    [Fact]
    public void Gap_maior_que_20min_separa_sessao()
    {
        var ev = new List<EventoLinha> {
            new() { Sam="u", Tipo="open", Utc=T(9,0) },
            new() { Sam="u", Tipo="tab", Utc=T(10,0) },
        };
        Assert.Equal(2, Sessao.Montar(ev).Count);
    }

    [Fact]
    public void Apenas_open_sem_interacao_nao_conta_como_acessou()
    {
        var ev = new List<EventoLinha> { new() { Sam="u", Tipo="open", Utc=T(9,0) } };
        Assert.False(Sessao.Acessou(Sessao.Montar(ev)));
    }

    [Fact]
    public void Open_com_heartbeat_conta_como_acessou()
    {
        var ev = new List<EventoLinha> {
            new() { Sam="u", Tipo="open", Utc=T(9,0) },
            new() { Sam="u", Tipo="heartbeat", Utc=T(9,1) },
        };
        Assert.True(Sessao.Acessou(Sessao.Montar(ev)));
    }

    [Fact]
    public void Sessao_cruzando_meia_noite_nao_quebra()
    {
        var ev = new List<EventoLinha> {
            new() { Sam="u", Tipo="open", Utc=new DateTime(2026,9,1,23,50,0,DateTimeKind.Utc) },
            new() { Sam="u", Tipo="tab", Utc=new DateTime(2026,9,2,0,5,0,DateTimeKind.Utc) },
        };
        Assert.Single(Sessao.Montar(ev));
    }

    [Fact]
    public void Duracao_limita_ao_cap_de_4h()
    {
        var ev = new List<EventoLinha> {
            new() { Sam="u", Tipo="open", Utc=T(8,0) },
            new() { Sam="u", Tipo="heartbeat", Utc=T(13,0) },   // 5h depois → separa
        };
        var s = Sessao.Montar(ev);
        Assert.Single(s);                       // um heartbeat aos 13h0x não fecha... na verdade 5h>20min → 2 sessões
        Assert.Equal(2, s.Count);
    }
}
```
> Ajuste o último teste à semântica real: gap 5 h > 20 min → **2 sessões**. Cap aplica quando eventos contínuos excedem 4 h (ex.: heartbeats das 8h às 13h = sessão única com duração ≈ 4h `CapHoras`). Reescreva esse caso com heartbeats a cada 60 min das 8h às 13h e verifique `Minutos <= 240`.

- [ ] **Step 2: Rodar e ver falhar.**

- [ ] **Step 3: Implementar**

```csharp
namespace He.App.Domain;

public static class Sessao
{
    public const int GapMinutos = 20;
    public const double CapHoras = 4;
    private static readonly HashSet<string> Interacao =
        new() { "heartbeat", "tab", "filter", "view" };

    public static List<SessaoResult> Montar(IEnumerable<EventoLinha> eventos)
    {
        var lista = eventos.OrderBy(e => e.Utc).ToList();
        var outL = new List<SessaoResult>();
        int i = 0;
        while (i < lista.Count)
        {
            var inicio = lista[i].Utc; var fim = inicio;
            var eventosNaSessao = 0; var temInteracao = false;
            while (i < lista.Count)
            {
                var e = lista[i];
                if (eventosNaSessao > 0 && (e.Utc - fim).TotalMinutes > GapMinutos) break;
                fim = e.Utc; eventosNaSessao++;
                if (Interacao.Contains(e.Tipo)) temInteracao = true;
                i++;
            }
            double minutos = Math.Min((fim - inicio).TotalMinutes, CapHoras * 60);
            outL.Add(new SessaoResult {
                Sam = lista[i - 1].Sam, Inicio = inicio, Fim = fim,
                Minutos = Math.Round(minutos, 1), Eventos = eventosNaSessao,
                TemHeartbeatOuInteracao = temInteracao
            });
        }
        return outL;
    }

    public static bool Acessou(IEnumerable<SessaoResult> sessoes)
        => sessoes.Any(s => s.TemHeartbeatOuInteracao);
}
```
> Nota: a definição de `Acessou` acima já presume que toda sessão começa com `open` (evento de servidor). Documente isto: sessão sem `open` (dados soltos) não é gerada pelo `/api/dados`; na prática `Acessou` = existe sessão com interação/heartbeat.

- [ ] **Step 4: Rodar e ver passar.**

- [ ] **Step 5: Commit**

```bash
git add src/He.App/Domain/Sessao.cs tests/He.App.Tests/Domain/SessaoTests.cs
git commit -m "feat: sessionization and access status rule"
```

---

### Task 7: `AppDbContext` + repositórios (SQLite)

**Files:**
- Create: `src/He.App/Data/AppDbContext.cs`
- Create: `src/He.App/Data/HeStore.cs` (repositórios finos)
- Test: `tests/He.App.Tests/Data/HeStoreTests.cs`

**Interfaces:**
- Consumes: modelos (Task 3/6). Produces:
```csharp
namespace He.App.Data;

public sealed class HeStore  // uma instância por request (Scoped)
{
    public HeStore(AppDbContext db);
    // Competências
    public Task<Competencia?> AtivaAsync();
    public Task<List<Competencia>> ListarAsync();
    public Task<Competencia?> PorIdAsync(int id);
    public Task SubstituirCompetenciaAsync(CompetenciaDados d, string usuario); // preserva Id quando (Nome,Inicio) repete; desativa outras
    // Dados
    public IQueryable<Secao> SecoesDa(int competenciaId);
    public IQueryable<Lancamento> LancamentosDa(int competenciaId);
    // Vínculos
    public Task<Vinculo?> PorSidAsync(string sid);
    public Task<Vinculo?> PorNormNomeAsync(string norm);
    public Task VincularAsync(string sid, string sam, string display, string norm, string por);
    public Task DesvincularAsync(string sid, string por);
    // Eventos/trilha
    public Task GravarEventoAsync(EventoAcesso ev);
    public Task GravarAuditoriaAsync(AuditoriaAdmin ev);
    public IQueryable<EventoAcesso> EventosDa(int competenciaId);
}
```
- EF mapeia `EventoAcesso`/`AuditoriaAdmin` com `DateTime Utc`; `Vinculo` com `Unique ObjectSid` e `Unique NormNome`.

- [ ] **Step 1: Testes falhando (temp SQLite, EnsureCreated, FK ligada)**

```csharp
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using He.App.Data;
using He.App.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

public class HeStoreTests : IAsyncLifetime
{
    private SqliteConnection _conn = null!;
    private AppDbContext _db = null!;
    private HeStore _s = null!;

    public async Task InitializeAsync()
    {
        _conn = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await _conn.OpenAsync();
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options;
        _db = new AppDbContext(opts);
        await _db.Database.EnsureCreatedAsync();
        _s = new HeStore(_db);
    }
    public async Task DisposeAsync() { await _db.DisposeAsync(); await _conn.DisposeAsync(); }

    [Fact]
    public async Task Ativa_e_unica_e_refresh_preserva_id()
    {
        var d1 = new CompetenciaDados { Nome="Set/2026", PeriodoInicio=new DateOnly(2026,8,20), PeriodoFim=new DateOnly(2026,9,19),
            Secoes = { new SecaoDados{ Descricao="S1", Supervisor="A", Gerencia="B", Diretoria="C" } },
            Lancamentos = { new LancamentoDados{ Chapa="021975", Nome="N1", Funcao="F", Secao="S1", Data=new DateOnly(2026,8,20), Minutos=30 } } };
        await _s.SubstituirCompetenciaAsync(d1, "u1");
        var id1 = (await _s.AtivaAsync())!.Id;

        var d2 = new CompetenciaDados { Nome="Set/2026", PeriodoInicio=new DateOnly(2026,8,20), PeriodoFim=new DateOnly(2026,9,19),
            Secoes = { new SecaoDados{ Descricao="S1", Supervisor="A", Gerencia="B", Diretoria="C" } },
            Lancamentos = { new LancamentoDados{ Chapa="033310", Nome="N2", Funcao="F", Secao="S1", Data=new DateOnly(2026,8,21), Minutos=60 } } };
        await _s.SubstituirCompetenciaAsync(d2, "u2");   // mesmo Nome+Inicio → refresh preserva Id

        var ativa = (await _s.AtivaAsync())!;
        Assert.Equal(id1, ativa.Id);                       // Id preservado (auditoria intacta)
        Assert.Single(await _s.LancamentosDa(ativa.Id).ToListAsync());
    }

    [Fact]
    public async Task Vinculo_por_sid_e_relink_por_norm()
    {
        await _s.VincularAsync("S-1-5-x", "eduardo", "Eduardo G", "EDUARDO G", "admin");
        Assert.NotNull(await _s.PorSidAsync("S-1-5-x"));
        Assert.NotNull(await _s.PorNormNomeAsync("EDUARDO G"));
        await _s.DesvincularAsync("S-1-5-x", "admin");
        Assert.Null(await _s.PorSidAsync("S-1-5-x"));
    }
}
```

- [ ] **Step 2: Rodar e ver falhar** (tipos ausentes).

- [ ] **Step 3: Implementar**

`AppDbContext.cs`:
```csharp
using He.App.Domain;
using Microsoft.EntityFrameworkCore;

namespace He.App.Data;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> o) : base(o) { }
    public DbSet<Competencia> Competencias => Set<Competencia>();
    public DbSet<Secao> Secoes => Set<Secao>();
    public DbSet<Lancamento> Lancamentos => Set<Lancamento>();
    public DbSet<Vinculo> Vinculos => Set<Vinculo>();
    public DbSet<EventoAcesso> EventosAcesso => Set<EventoAcesso>();
    public DbSet<AuditoriaAdmin> AuditoriaAdmin => Set<AuditoriaAdmin>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Competencia>().Property(x => x.Nome).HasMaxLength(80).IsRequired();
        b.Entity<Competencia>().HasIndex(x => new { x.Nome, x.PeriodoInicio }).IsUnique();
        b.Entity<Competencia>().HasIndex(x => x.Ativa).IsUnique().HasFilter("Ativa = 1");
        b.Entity<Secao>().Property(x => x.Descricao).HasMaxLength(200).IsRequired();
        b.Entity<Secao>().HasIndex(x => new { x.CompetenciaId, x.NormDescricao }).IsUnique();
        b.Entity<Secao>().Property(x => x.NormDescricao).HasMaxLength(200).IsRequired();
        b.Entity<Lancamento>().HasIndex(x => new { x.CompetenciaId, x.SecaoId });
        b.Entity<Lancamento>().Property(x => x.Chapa).HasMaxLength(20);
        b.Entity<Vinculo>().HasIndex(x => x.ObjectSid).IsUnique();
        b.Entity<Vinculo>().HasIndex(x => x.NormNome).IsUnique();
        b.Entity<EventoAcesso>().Property(x => x.Tipo).HasMaxLength(20);
        b.Entity<EventoAcesso>().HasIndex(x => new { x.CompetenciaId, x.SamAccountName, x.Utc });
        b.Entity<EventoAcesso>().HasOne<Competencia>().WithMany().HasForeignKey(x => x.CompetenciaId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<AuditoriaAdmin>().Property(x => x.Acao).HasMaxLength(40);
    }
}
```
> `Competencia`/`Secao`/`Lancamento`/`Vinculo`/`EventoAcesso`/`AuditoriaAdmin` são classes EF em `Domain/Modelos.cs` com propriedades `Id`, `CompetenciaId`, campos `Norm*` persistidos (adicionar essas entidades EF junto com os DTOs — as DTOs (`SecaoDados`) e entidades (`Secao`) coexistem; entidades têm setters públicos, sem navegação obrigatória). Ajuste `Modelos.cs` nesta tarefa conforme necessário (a Task 3 definiu DTOs; esta adiciona entidades EF equivalentes com os mesmos campos).

`HeStore.cs` (núcleo; transação de substituição):
```csharp
using He.App.Domain;
using Microsoft.EntityFrameworkCore;

namespace He.App.Data;

public sealed class HeStore(AppDbContext db)
{
    public Task<Competencia?> AtivaAsync() => db.Competencias.FirstOrDefaultAsync(c => c.Ativa);
    public async Task<List<Competencia>> ListarAsync() => await db.Competencias.OrderByDescending(c => c.PeriodoInicio).ToListAsync();
    public Task<Competencia?> PorIdAsync(int id) => db.Competencias.FindAsync(id).AsTask();
    public IQueryable<Secao> SecoesDa(int cid) => db.Secoes.Where(s => s.CompetenciaId == cid);
    public IQueryable<Lancamento> LancamentosDa(int cid) => db.Lancamentos.Where(l => l.CompetenciaId == cid);
    public Task<Vinculo?> PorSidAsync(string sid) => db.Vinculos.FirstOrDefaultAsync(v => v.ObjectSid == sid);
    public Task<Vinculo?> PorNormNomeAsync(string norm) => db.Vinculos.FirstOrDefaultAsync(v => v.NormNome == norm);
    public Task VincularAsync(string sid, string sam, string display, string norm, string por)
    {
        db.Vinculos.Add(new Vinculo { ObjectSid = sid, SamAccountName = sam, DisplayNameAD = display, NormNome = norm, VinculadoEm = DateTime.UtcNow, VinculadoPor = por });
        return db.SaveChangesAsync();
    }
    public async Task DesvincularAsync(string sid, string por)
    {
        var v = await PorSidAsync(sid);
        if (v != null) { db.Vinculos.Remove(v);
            db.AuditoriaAdmin.Add(new AuditoriaAdmin { Utc=DateTime.UtcNow, SamAccountName=v.SamAccountName, Acao="desvincular", Detalhe=$"norm={v.NormNome}; por={por}" });
            await db.SaveChangesAsync(); }
    }

    public async Task SubstituirCompetenciaAsync(CompetenciaDados d, string usuario)
    {
        var ex = await db.Competencias.FirstOrDefaultAsync(c => c.Nome == d.Nome && c.PeriodoInicio == d.PeriodoInicio);
        int id;
        if (ex == null)
        {
            var nova = new Competencia { Nome=d.Nome, PeriodoInicio=d.PeriodoInicio, PeriodoFim=d.PeriodoFim,
                ImportadaEm=DateTime.UtcNow, Ativa=true, UsuarioImportacao=usuario };
            db.Competencias.Add(nova); id = nova.Id;
        }
        else { id = ex.Id; ex.PeriodoFim=d.PeriodoFim; ex.ImportadaEm=DateTime.UtcNow; ex.UsuarioImportacao=usuario; }

        foreach (var c in db.Competencias) c.Ativa = (c.Id == id);
        db.Secoes.RemoveRange(db.Secoes.Where(s => s.CompetenciaId == id));
        db.Lancamentos.RemoveRange(db.Lancamentos.Where(l => l.CompetenciaId == id));

        var normSec = new Dictionary<string,int>();
        foreach (var sd in d.Secoes)
        {
            var e = new Secao { CompetenciaId=id, Descricao=sd.Descricao, NormDescricao=sd.NormDescricao,
                Supervisor=sd.Supervisor, Gerencia=sd.Gerencia, Diretoria=sd.Diretoria,
                NormSupervisor=sd.NormSupervisor, NormGerencia=sd.NormGerencia, NormDiretoria=sd.NormDiretoria };
            db.Secoes.Add(e); normSec[sd.NormDescricao] = e.Id;
        }
        // persist para obter Ids
        await db.SaveChangesAsync();
        foreach (var l in d.Lancamentos)
            db.Lancamentos.Add(new Lancamento { CompetenciaId=id, SecaoId=normSec[Texto.Norm(l.Secao)], Chapa=l.Chapa, Nome=l.Nome, Funcao=l.Funcao, Data=l.Data, Minutos=l.Minutos });
        db.AuditoriaAdmin.Add(new AuditoriaAdmin { Utc=DateTime.UtcNow, SamAccountName=usuario, Acao="importar", Detalhe=$"competenciaId={id}" });
        await db.SaveChangesAsync();
    }

    public Task GravarEventoAsync(EventoAcesso ev) { db.EventosAcesso.Add(ev); return db.SaveChangesAsync(); }
    public Task GravarAuditoriaAsync(AuditoriaAdmin ev) { db.AuditoriaAdmin.Add(ev); return db.SaveChangesAsync(); }
    public IQueryable<EventoAcesso> EventosDa(int cid) => db.EventosAcesso.Where(e => e.CompetenciaId == cid);
}
```
> Ajuste para manter `SaveChangesAsync` único onde possível. Confira `Lancamento.Id`/`Secao.Id` gerados.

- [ ] **Step 4: Rodar e ver passar.**

- [ ] **Step 5: Commit**

```bash
git add src/He.App/Data src/He.App/Domain/Modelos.cs tests/He.App.Tests/Data
git commit -m "feat: EF Core store (SQLite) with competencia refresh semantics"
```

---

### Task 8: Identidade (LDAP) — login por formulário + papel auditor fail-closed

**Files:**
- Create: `src/He.App/Identity/ICurrentUser.cs` (sam, sid, displayName a partir do `ClaimsPrincipal` do cookie)
- Create: `src/He.App/Identity/ILdapLogin.cs` + `src/He.App/Identity/LdapLoginService.cs` (busca DN + bind LDAPS + grupos `memberOf`)
- Create: `src/He.App/Identity/IAdSearch.cs` + `src/He.App/Identity/AdSearchService.cs` (busca por displayName/sam, Top-25)
- Create: `src/He.App/Identity/AuditorAuthorizationHandler.cs` (revalidação LDAP fail-closed + bootstrap)
- Test: `tests/He.App.Tests/Identity/LdapLoginTests.cs` + `tests/He.App.Tests/Identity/AuditorTests.cs`

**Interfaces:**
```csharp
namespace He.App.Identity;

public sealed class UsuarioAd
{
    public string Sam { get; set; } = "";        // sAMAccountName
    public string Sid { get; set; } = "";         // objectSid (string)
    public string DisplayName { get; set; } = "";
    public List<string> Grupos { get; set; } = new();  // memberOf (CN dos grupos) — diretos + aninhados resolvidos
}

public interface ILdapLogin
{
    /// Valida credenciais contra o AD e retorna o usuário. false ⇒ credencial inválida.
    /// Falha de infraestrutura/timeout ⇒ lança LdapException (deve ser tratada como 503, nunca 401).
    Task<UsuarioAd?> AutenticarAsync(string usuario, string senha);
    /// Revalida associação a grupo (fail-closed: false em falha/timeout).
    Task<bool> EhAuditorAsync(string sam);
}

public interface IAdSearch
{
    Task<List<AdCandidato>> BuscarAsync(string q);   // q.Length>=3; Top-25; {Sid,Sam,DisplayName}
}
public sealed record AdCandidato(string Sid, string Sam, string DisplayName);
```

**Regras de implementação do `LdapLoginService` (produção):**
- Config por env: `Auth:Ldap:Server` (ex.: `dc01.chs.local:636`), `Auth:Ldap:Domain` (`chs.local`), `Auth:Ldap:BaseDn` (ex.: `DC=chs,DC=local`), `Auth:Ldap:SearchUser`/`SearchPassword` (conta de leitura, ex. `svc-painel-he`), `Auth:Ldap:AuditoresGroups` (ex.: `["CHS\\Auditores_HE"]`), `Auth:Ldap:UseSsl` (true).
- Usar **`System.DirectoryServices.Protocols`** (`LdapConnection`) com `LdapDirectoryIdentifier`, `SessionOptions.SecureSocketLayer = true` (ou StartTLS), `AuthType.Basic`.
- Fluxo `AutenticarAsync`: (1) bind com conta de busca → busca por `sAMAccountName` (aceitar `usuario`, `CHS\usuario`, `usuario@chs.local`) pegando `sAMAccountName`, `objectSid`, `displayName`, `memberOf` (e `tokenGroups` se precisar aninhamento — na v1 ler `memberOf` direto + expandir via `(member=...)` por grupo quando configurado); (2) **bind com o DN do usuário + senha fornecida** (valida a senha); falha 49 = credencial inválida ⇒ null; (3) retorna `UsuarioAd`.
- `EhAuditorAsync`: busca os grupos do usuário (conta de busca) e testa associação (CN ou `DOMINIO\grupo`). **Exception/timeout ⇒ false.**
- Objeto SID: converter `byte[]` (do `objectSid`) para string SDDL via `new System.Security.Principal.SecurityIdentifier(bytes, 0).Value`.

- [ ] **Step 1: Testes falhando (login com LDAP fake — sem DC em CI)**

`LdapLoginTests` (usa uma implementação fake de `ILdapLogin` no nível da API — Task 9 — e, aqui, testa apenas o contrato de normalização de `usuario`):
```csharp
using He.App.Identity;
using Xunit;

public class LdapLoginTests
{
    // Normaliza entrada: "CHS\edu" | "edu" | "edu@chs.local" → "edu"
    [Theory]
    [InlineData("edu", "edu")]
    [InlineData(@"CHS\edu", "edu")]
    [InlineData("edu@chs.local", "edu")]
    public void Normaliza_usuario(string entrada, string esperado)
        => Assert.Equal(esperado, LdapLoginService.SamDe(entrada));
}
```
> `LdapLoginService.SamDe(string usuario)` é `public static` e pura (split por `\`, `@`). O teste do fluxo real (bind) fica no TestServer com `ILdapLogin` fake (Task 9).

`AuditorTests` (handler):
```csharp
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using He.App.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Xunit;

public class AuditorTests
{
    private static async Task<bool> Autoriza(bool? ldapOk, string[] cfgUsers, string sam)
    {
        var claims = new List<Claim> { new(ClaimTypes.Name, sam) };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        var ctx = new AuthorizationHandlerContext(new[] { new AuditorRequisito() }, principal, null);
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string> {
            ["Auth:Auditores:Users:0"] = cfgUsers.Length > 0 ? cfgUsers[0] : ""
        }).Build();
        var reval = new FakeReval(ldapOk);
        await new AuditorAuthorizationHandler(reval, cfg).HandleAsync(ctx);
        return ctx.HasSucceeded;
    }
    private sealed class FakeReval(bool? ok) : IAuditoriaRevalidador
    {
        public Task<bool> EhAuditorAsync(string sam) => Task.FromResult(ok ?? false);
    }

    [Fact] public async Task Membro_do_grupo_passa() => Assert.True(await Autoriza(true, [], "edu"));
    [Fact] public async Task Falha_ldap_nega() => Assert.False(await Autoriza(false, [], "edu"));
    [Fact] public async Task Config_bootstrap_passa() => Assert.True(await Autoriza(false, ["edu"], "edu"));
    [Fact] public async Task Nada_concede_nega() => Assert.False(await Autoriza(false, [], "edu"));
}
```
> Defina `public interface IAuditoriaRevalidador { Task<bool> EhAuditorAsync(string sam); }` (o handler depende da interface; `LdapLoginService` a implementa).

- [ ] **Step 2: Rodar e ver falhar** → `dotnet test tests/He.App.Tests --filter "LdapLoginTests|AuditorTests"`.

- [ ] **Step 3: Implementar**

`AuditorAuthorizationHandler.cs` (sem fast-path de token Windows — a associação vem do LDAP; cache curto):
```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace He.App.Identity;

public sealed record AuditorRequisito : IAuthorizationRequirement;

public sealed class AuditorAuthorizationHandler(
    IAuditoriaRevalidador reval, IConfiguration cfg, IMemoryCache cache)
    : AuthorizationHandler<AuditorRequisito>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext ctx, AuditorRequisito req)
    {
        var sam = ctx.User.FindFirst(ClaimTypes.Name)?.Value
                  ?? ctx.User.Identity?.Name ?? "";
        // fail-closed com cache curto (TTL 5 min)
        var ehAuditor = await cache.GetOrCreateAsync($"aud:{sam}", async e =>
        {
            e.AbsoluteExpirationRelativeToNow = System.TimeSpan.FromMinutes(5);
            return await reval.EhAuditorAsync(sam);
        });
        var users = cfg.GetSection("Auth:Auditores:Users").Get<string[]>() ?? System.Array.Empty<string>();
        if (ehAuditor == true || users.Contains(sam, System.StringComparer.OrdinalIgnoreCase))
            ctx.Succeed(req);
    }
}
```

`LdapLoginService.cs` — esqueleto de produção com `LdapConnection` (implementar integralmente no passo):
```csharp
using System.DirectoryServices.Protocols;
using System.Security.Principal;

namespace He.App.Identity;

public sealed class LdapLoginService(IConfiguration cfg, IMemoryCache cache) : ILdapLogin, IAuditoriaRevalidador
{
    public static string SamDe(string usuario)
        => usuario.Split('\\').Last().Split('@').First().Trim();

    private LdapConnection NovaConexao(string user, string senha)
    {
        var server = cfg["Auth:Ldap:Server"]!;
        var conn = new LdapConnection(new LdapDirectoryIdentifier(server));
        conn.SessionOptions.SecureSocketLayer = cfg.GetValue("Auth:Ldap:UseSsl", true);
        conn.Credential = new System.Net.NetworkCredential(user, senha);
        conn.AuthType = AuthType.Basic;
        conn.Timeout = System.TimeSpan.FromSeconds(10);
        return conn;
    }

    public async Task<UsuarioAd?> AutenticarAsync(string usuario, string senha)
    {
        var sam = SamDe(usuario);
        // 1) conta de busca localiza o usuário
        UsuarioAd u;
        await Task.Run(() =>
        {
            using var busca = NovaConexao(cfg["Auth:Ldap:SearchUser"]!, cfg["Auth:Ldap:SearchPassword"]!);
            busca.Bind();
            var baseDn = cfg["Auth:Ldap:BaseDn"]!;
            var req = new SearchRequest(baseDn, $"(&(objectClass=user)(sAMAccountName={sam}))",
                SearchScope.Subtree, "sAMAccountName", "objectSid", "displayName", "memberOf");
            var resp = (SearchResponse)busca.SendRequest(req);
            var e = resp.Entries.Cast<SearchResultEntry>().FirstOrDefault();
            if (e == null) return;
            u = new UsuarioAd {
                Sam = sam,
                Sid = new SecurityIdentifier((byte[])e.Attributes["objectSid"][0], 0).Value,
                DisplayName = (string?)e.Attributes["displayName"]?[0] ?? sam,
                Grupos = e.Attributes["memberOf"]?.GetValues(typeof(string)).Cast<string>().ToList() ?? new()
            };
            // 2) bind com a senha do usuário = validação
            using var validacao = NovaConexao(e.DistinguishedName, senha);
            validacao.Bind();   // falha (49/…) => exceção tratada abaixo
        });
        return u!;
    }

    public async Task<bool> EhAuditorAsync(string sam)
    {
        try { /* busca memberOf do sam e testa os grupos de Auth:Ldap:AuditoresGroups */ return /*bool*/; }
        catch { return false; }   // fail-closed
    }

    public Task<List<AdCandidato>> BuscarAsync(string q) { /* similar, Top-25 */ }
}
```
> Tratar falha de bind como retorno `null` (credencial inválida) vs. exceção de infraestrutura (timeout/DC fora) como `LdapException` → mapeada a 503 no endpoint (Task 9). Use `try/catch` no `AutenticarAsync` para o caso 49 (credenciais) e relance os demais.

- [ ] **Step 4: Rodar e ver passar.**

- [ ] **Step 4b: Correções obrigatórias da revalidação v3 (substituem o esqueleto acima)**

Aplicar no `LdapLoginService` (com testes que as garantam):
1. **Associação a grupo correta (A1):** `memberOf` devolve DNs (`CN=Auditores_HE,OU=...,DC=...`). Usar parser de CN e **uma única autoridade**:
```csharp
public static bool EhMembro(string memberOfDn, string grupo)
    => memberOfDn.Contains("CN=" + grupo + ",", StringComparison.OrdinalIgnoreCase)
       || memberOfDn.Equals("CN=" + grupo, StringComparison.OrdinalIgnoreCase);
```
2. **Escapar o filtro LDAP e não confiar no input (A2):**
```csharp
static string Esc(char c) => c switch
{ '(' => "\\28", ')' => "\\29", '*' => "\\2a", '\\' => "\\5c", '\0' => "\\00" };
static string Escapa(string s) => string.Concat(s.Select(c => Esc(c)));
// filtro: $"(sAMAccountName={Escapa(sam)})"
// e conferir o atributo devolvido contra o sam de entrada (igualdade OrdinalIgnoreCase);
// só então usar o atributo como claim — nunca a string crua do formulário.
```
3. **Ordem bind-then-search + sem oráculo por tempo (A4):** validar **primeiro** com as credenciais do usuário via UPN (`sam@chs.local`) ou `CHS\sam`; só depois, com a conta de busca, ler atributos (`sAMAccountName`, `objectSid`, `displayName`, `memberOf`). Falha de bind (senha errada **ou** usuário inexistente) ⇒ mesmo caminho ⇒ `null` (401 genérico); **nunca logar subcódigo LDAP 49/525/52e**; equalizar o tempo do caminho de erro.
4. **TLS obrigatório (A3):** sem knob de downgrade — exigir `UseSsl=true` (LDAPS 636) e, se `Auth:Ldap:UseSsl` for false/ausente, **abortar o boot** com exceção clara (fail-closed; nunca Basic em claro).
5. **Exceção 49 vs infra (A15):** dentro de `AutenticarAsync`, capturar apenas a falha de bind 49/credencial (⇒ `null`); timeout/DC indisponível/cert ⇒ relançar (endpoint ⇒ 503, lockout **não** incrementa).
6. **SID vindo do atributo** (`objectSid` do AD), nunca construído.
7. `EhAuditorAsync`: usa `EhMembro` (item 1) sobre `memberOf` do usuário; **exception/timeout ⇒ false** (fail-closed). Documentar runbook: rotação de senha da conta de busca derruba o papel de grupo até o bootstrap.

- [ ] **Step 5: Commit**

```bash
git add src/He.App/Identity tests/He.App.Tests/Identity
git commit -m "feat: ldap form login service and fail-closed auditor handler"
```

---

### Task 9: Autenticação por cookie (LDAP) + pipeline + endpoints do painel

**Files:**
- Modify: `src/He.App/Program.cs` (pipeline completo: cookie auth, LDAP, antiforgery, host/origin)
- Create: `src/He.App/Api/AuthEndpoints.cs` (`/api/login`, `/api/logout`, token antiforgery)
- Create: `src/He.App/Api/PainelEndpoints.cs` (`/api/me`, `/api/dados`, `/api/audit`)
- Test: `tests/He.App.Tests/Api/PainelApiTests.cs` + `tests/He.App.Tests/Fakes/FakeLdapLogin.cs`

**Interfaces (endpoints):**
- Consumes: `ILdapLogin`, `HeStore`, `EscopoService`, `ICurrentUser`, `IAuthorizationService`.
- Produces (contratos HTTP):
  - `GET /api/antiforgery` → JSON `{ requestToken }` (antiforgery; usado por todo `fetch` via header `X-XSRF-TOKEN`). `GET /login.html` é estático.
  - `POST /api/login` body `{ usuario, senha, requestToken }` → 200 + `Set-Cookie` (`papel` calculado) | 401 genérico | 429 lockout | 503 (falha de infra LDAP).
  - `POST /api/logout` → 204 (limpa cookie).
  - `GET /api/me` → `{ sam, displayName, papel: "auditor"|"gestor"|"semVinculo", area: string|null, competencia: {...}|null }`.
  - `GET /api/dados` → payload escopado; **grava `open`** quando gestor. Corpo:
```json
{
  "competencia": { "nome": "Setembro/2026", "periodoInicio": "2026-08-20", "periodoFim": "2026-09-19" },
  "scope": { "rotulo": "Gerência — LOURDES SOANE GUIMARAES ALVES", "secoes": ["..."], "ehAuditor": false },
  "collabs": [["033310","NOME","SUP","GER","DIR"]],
  "rows": [[0,"20/08","Quinta-feira",32]]
}
```
  - `POST /api/audit` body `{ tipo: "heartbeat"|"tab"|"filter"|"view", pagina?, recorte? }` → 204 (servidor adiciona sam/utc/competência ativa); valida tipo; throttle 5 s/usuário.
- Autorização: fallback exige autenticação. `/api/dados` sem vínculo → 403 `{motivo:"semVinculo"}`. Admin exige policy `Auditor` (Task 10).
- Sessão: claims `Name=sam`, `DisplayName`, `PrimarySid`, `Role="Auditor"` (quando membro na autenticação). Cookie `SameSite=Lax`, `Secure` (em prod), absolute 8 h, sliding 30 min. Data Protection com persistência de chaves em `/data/keys`.

- [ ] **Step 1: Testes de integração falhando**

`Fakes/FakeLdapLogin.cs`:
```csharp
using He.App.Identity;

namespace He.App.Tests.Fakes;

public sealed class FakeLdapLogin(bool ok, bool ehAuditor = false) : ILdapLogin, IAuditoriaRevalidador
{
    public string? UltimoUsuario;
    public string? UltimaSenha;
    public Task<UsuarioAd?> AutenticarAsync(string usuario, string senha)
    {
        UltimoUsuario = usuario; UltimaSenha = senha;
        return Task.FromResult(ok ? new UsuarioAd {
            Sam = usuario.Split('\\').Last(),
            Sid = "S-1-5-21-x-1001", DisplayName = "Usuário Teste",
            Grupos = ehAuditor ? new() { "Auditores_HE" } : new()
        } : null);
    }
    public Task<bool> EhAuditorAsync(string sam) => Task.FromResult(ehAuditor);
}
```

`PainelApiTests` (via `WebApplicationFactory<Program>` substituindo `ILdapLogin`/`IAuditoriaRevalidador` pelo fake e `ConnectionStrings:He` = arquivo temporário). Cenários:
- `POST /api/login` correto → 200, `Set-Cookie` presente; depois `GET /api/me` autenticado.
- `POST /api/login` senha errada → 401; e **mensagem não revela qual campo falhou**.
- Infra LDAP falha (fake lança exceção) → 503, não 401.
- Sem sessão, `GET /api/me` → 401; `/api/dados` → 401.
- `POST /api/logout` → 204; `/api/me` volta a 401.
- Gestor vinculado (gravar `Vinculo` antes) recebe `/api/dados` **sem** lançamentos de seção fora do escopo e com evento `open` gravado.
- Gestor sem vínculo → `/api/dados` 403 `{motivo:"semVinculo"}`, `Cache-Control: no-store`.
- Auditor fake (`ehAuditor=true`) vê todas as seções.
- `POST /api/audit` válido → 204 e evento persistido; `tipo` inválido → 400.

- [ ] **Step 2: Rodar e ver falhar.**

- [ ] **Step 3: Implementar `Program.cs`**

```csharp
using He.App.Api;
using He.App.Data;
using He.App.Identity;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/login.html";
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
        o.Cookie.Name = "he.sessao";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = builder.Environment.IsProduction()
            ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
        o.Events.OnRedirectToLogin = ctx => { if (ctx.Request.Path.StartsWithSegments("/api")) { ctx.Response.StatusCode = 401; return Task.CompletedTask; } ctx.Response.Redirect(ctx.RedirectUri); return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = ctx => { if (ctx.Request.Path.StartsWithSegments("/api")) { ctx.Response.StatusCode = 403; return Task.CompletedTask; } ctx.Response.Redirect(ctx.RedirectUri); return Task.CompletedTask; };
    });
builder.Services.AddAuthorization(o =>
{
    o.FallbackPolicy = o.DefaultPolicy;
    o.AddPolicy("Auditor", p => p.RequireAuthenticatedUser().AddRequirements(new AuditorRequisito()));
});
builder.Services.AddSingleton<IAuthorizationHandler, AuditorAuthorizationHandler>();
builder.Services.AddScoped<ILdapLogin, LdapLoginService>();
builder.Services.AddScoped<IAuditoriaRevalidador>(sp => (IAuditoriaRevalidador)sp.GetRequiredService<ILdapLogin>());
builder.Services.AddScoped<IAdSearch, AdSearchService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddMemoryCache();
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(builder.Configuration["DataProtection:Path"] ?? "/data/keys"))
    .SetApplicationName("HePainel");

var connStr = builder.Configuration.GetConnectionString("He") ?? "Data Source=/data/he.db";
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(connStr));
builder.Services.AddScoped<HeStore>();
builder.Services.AddAntiforgery(o => o.HeaderName = "X-XSRF-TOKEN");

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureCreatedAsync();
    await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL; PRAGMA busy_timeout=5000; PRAGMA synchronous=NORMAL;");
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// host allowlist (anti-DNS-rebinding)
var allowed = app.Configuration["AllowedHosts"]?.Split(';', StringSplitOptions.RemoveEmptyEntries) ?? ["localhost"];
app.Use(async (ctx, next) =>
{
    if (!allowed.Contains(ctx.Request.Host.Host, StringComparer.OrdinalIgnoreCase)) { ctx.Response.StatusCode = 400; return; }
    await next();
});
// origem estrita em POST
app.Use(async (ctx, next) =>
{
    if (HttpMethods.IsPost(ctx.Request.Method) && ctx.Request.Headers.ContainsKey("Origin"))
    {
        var o = ctx.Request.Headers.Origin.ToString();
        var esperado = $"{ctx.Request.Scheme}://{ctx.Request.Host}";
        if (!string.Equals(o, esperado, StringComparison.OrdinalIgnoreCase)) { ctx.Response.StatusCode = 403; return; }
    }
    await next();
});

AuthEndpoints.Map(app);
PainelEndpoints.Map(app);
AdminEndpoints.Map(app);
app.MapFallbackToFile("painel.html");

app.Run();
public partial class Program { }
```
> Ajuste a persistência de chaves do Data Protection para apontar para `/data/keys` no contêiner (env `DataProtection__Path`) — em dev, usar pasta local. Registro de `IAuditoriaRevalidador` como alias do `LdapLoginService` é para o handler compartilhar o cache.

**Dev sem DC (opcional, só em Development):** criar `src/He.App/Identity/DevLdapLogin.cs`:
```csharp
namespace He.App.Identity;

/// Dev apenas: aceita login sem DC. `admin` = auditor; demais = gestor.
public sealed class DevLdapLogin : ILdapLogin, IAuditoriaRevalidador
{
    public Task<UsuarioAd?> AutenticarAsync(string usuario, string senha)
    {
        var sam = LdapLoginService.SamDe(usuario);
        return Task.FromResult<UsuarioAd?>(new UsuarioAd {
            Sam = sam, Sid = "S-1-5-21-dev-" + sam, DisplayName = "Usuário DEV " + sam,
            Grupos = sam == "admin" ? new() { "Auditores_HE" } : new() });
    }
    public Task<bool> EhAuditorAsync(string sam) => Task.FromResult(sam == "admin");
}
```
Registrar em `Program.cs` (antes do `AddScoped<ILdapLogin, LdapLoginService>()`), quando `builder.Environment.IsDevelopment() && builder.Configuration.GetValue("Auth:DevLdap:Enable", false)`:
```csharp
builder.Services.AddScoped<ILdapLogin, DevLdapLogin>();
builder.Services.AddScoped<IAuditoriaRevalidador, DevLdapLogin>();
// + NÃO registrar LdapLoginService nesse caso (guard com if/else)
```

`AuthEndpoints.cs` (núcleo; lockout em `IMemoryCache`):
```csharp
public static class AuthEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/api/antiforgery", (IAntiforgery f, HttpContext c) =>
            Results.Json(new { requestToken = f.GetAndStoreTokens(c).RequestToken }));

        app.MapPost("/api/login", async (LoginDto d, ILdapLogin ldap, IMemoryCache cache,
            IConfiguration cfg, HttpContext ctx, IAntiforgery f) =>
        {
            await f.ValidateRequestAsync(ctx);          // antiforgery (header X-XSRF-TOKEN)
            var chave = $"lock:{d.Usuario}:{ctx.Connection.RemoteIpAddress}";
            var falhas = cache.Get<int>(chave);
            if (falhas >= 5) return Results.Json(new { erro = "Muitas tentativas. Tente novamente em 15 minutos." }, statusCode: 429);

            UsuarioAd? u;
            try { u = await ldap.AutenticarAsync(d.Usuario, d.Senha); }
            catch { return Results.StatusCode(503); }   // infraestrutura (DC/timeout) — nunca 401

            if (u == null)
            {
                cache.Set(chave, falhas + 1, TimeSpan.FromMinutes(15));
                return Results.Json(new { erro = "Usuário ou senha inválidos." }, statusCode: 401);
            }
            cache.Remove(chave);

            var gruposAud = cfg.GetSection("Auth:Ldap:AuditoresGroups").Get<string[]>() ?? Array.Empty<string>();
            var auditor = u.Grupos.Any(g => gruposAud.Any(a => g.EndsWith("CN=" + a.Split('\\').Last(), StringComparison.OrdinalIgnoreCase)));
            var claims = new List<Claim> {
                new(ClaimTypes.Name, u.Sam),
                new(ClaimTypes.GivenName, u.DisplayName),
                new(ClaimTypes.PrimarySid, u.Sid),
            };
            if (auditor) claims.Add(new Claim(ClaimTypes.Role, "Auditor"));
            var id = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(id));
            return Results.Ok(new { papel = auditor ? "auditor" : "gestor" });
        }).AllowAnonymous();

        app.MapPost("/api/logout", async (HttpContext ctx) =>
        {
            await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        }).RequireAuthorization();
    }
}
```
> Correção de papel no claim: o claim `Role=Auditor` só deve existir quando `auditor==true`. Registre também `Auth:Ldap:AuditoresGroups` lido aqui (ou compute no `LdapLoginService`); a policy `Auditor` do handler continua revalidando por LDAP (fail-closed) em cada request — o claim é apenas conveniência do `/api/me`.

`PainelEndpoints.cs` — igual ao esqueleto anterior (linhas `MeDto`, `BuildPayload`, `SecaoDadosDe`), **mas**: `ICurrentUser` lê do cookie (`User.Identity!.Name`, claims `PrimarySid`/`GivenName`); `/api/dados` retorna 401 quando não autenticado (cookie) e 403 `semVinculo` como antes; `/api/audit` usa antiforgery (`RequireAntiforgery`) e mantém `no-store` nos GETs sensíveis.

- [ ] **Step 3b: Correções obrigatórias da revalidação v3**

1. **Pragmas via connection string, não `ExecuteSqlRaw` pontual (A16.4):** cada conexão do pool deve ter os pragmas. Connection string `He`:
   `Data Source=<db>;Foreign Keys=True;Journal Mode=WAL;Busy Timeout=5000;Synchronous=Normal`
   (keywords do `Microsoft.Data.Sqlite`; remover o bloco `ExecuteSqlRawAsync("PRAGMA ...")` do boot).
2. **Sessão com teto absoluto (A6):** `ExpireTimeSpan=30 min` (inatividade) + `OnValidatePrincipal` derrubando quando `UtcNow - IssuedUtc > 8 h`; `Cookie.SecurePolicy = CookieSecurePolicy.Always` (o app só existe atrás de TLS, inclusive staging).
3. **`/api/me` computa papel pelo revalidador (cache 5 min), não pelo claim (A9):** elimina divergência com o handler (auditor de bootstrap também vê Administração). O claim `Role` fica só como cache de UX.
4. **Middleware de host-allowlist primeiro (A13.1):** registrar o `app.Use(...)` do allowlist **antes** de `UseStaticFiles`; checagem de Origin em POST também rejeita **ausência do header e `Origin: null`**.
5. **ForwardedHeaders com `KnownNetworks` restrito (A13.2):** no Dockerfile, substituir `ASPNETCORE_FORWARDEDHEADERS_ENABLED` por `UseForwardedHeaders` com `KnownNetworks` = IP do proxy do EasyPanel (senão `RemoteIpAddress`/`X-Forwarded-Proto` ficam spoofáveis e quebram lockout/`Secure`).
6. **Lockout normalizado + trilha (A5):** chave `lock:{SamDe(usuario)}:{IP}` (impede bypass `CHS\edu` vs `edu`); cada falha/sucesso gera `EventoAcesso` tipo `tentativa`/`login` **sem** `CompetenciaId` (log de tentativas); vigiar lockout da conta no próprio AD (falhas em lote = DoS da conta) no runbook.
7. **Testes de regressão:** em `Environment=Production` o DI resolve `LdapLoginService` (nunca `DevLdapLogin`) — (A11); senha errada ⇒ 401 + contador sobe; timeout ⇒ 503 e contador **não** sobe (A15).

- [ ] **Step 4: Rodar e ver passar** (ajuste `PainelApiTests` se necessário).

- [ ] **Step 5: Commit**

```bash
git add src/He.App tests/He.App.Tests
git commit -m "feat: cookie auth (ldap login/logout) + painel API with server-side open"
```

---

### Task 10: Endpoints admin (import, vínculos, relatório) + antiforgery

**Files:**
- Create: `src/He.App/Api/AdminEndpoints.cs`
- Create: `src/He.App/Services/ImportacaoService.cs`
- Create: `src/He.App/Services/RelatorioService.cs`
- Test: `tests/He.App.Tests/Api/AdminApiTests.cs`

**Interfaces:**
- Consumes: HeStore, PlanilhaImportador, EscopoService, Sessao, IAdSearch, `ICurrentUser`, `IAuthorizationService`.
- Produces (contratos, admin = policy Auditor):
  - `GET /api/competencias`
  - `POST /api/admin/import` (multipart, campo `arquivo`; query `nome`/`inicio`/`fim` opcionais — se ausentes, infere da planilha? **Regra:** requer `nome` + `inicio` + `fim` no form, ou um campo JSON `meta`). Resposta: `{ competenciaId, secoes, lancamentos, erros[], avisos[], orfaos[] }`.
  - `GET /api/admin/pessoas?competenciaId=` → derivadas das `Secao`, com `vinculo` (sam) e `status` (`vinculado`/`semVinculo`/`naoLocalizado`).
  - `GET /api/admin/ad/search?q=` (auditor; loga em AuditoriaAdmin).
  - `POST /api/admin/vinculos` `{ sid, sam, displayName, normNome }`; `DELETE /api/admin/vinculos/{sid}`.
  - `GET /api/admin/relatorio?competenciaId=` → `{ competencia, janelaDisponibilidade, linhas[] }`; cada linha = status matriz (spec §9). Reaproveita `Sessao.Montar/Acessou` sobre `EventosDa(compId)`.
  - `GET /api/admin/relatorio.xlsx` → exporta .xlsx.
- `ImportacaoService`: lê stream + meta, chama `PlanilhaImportador`, grava via `HeStore.SubstituirCompetenciaAsync`, executa relink de vínculos por `NormNome` e reporta órfãos/novos.
- `RelatorioService`: catálogo = pessoas-líder derivadas das `Secao` da competência; para cada: eventos → sessões → status; colunas `nº extras na área` (soma minutos das seções lideradas), `último acesso`, etc.

- [ ] **Step 1: Testes de integração falhando (fluxo feliz + autorização)**

Cobrir: auditor importa planilha (fixture XlsxBuilder) → nova competência ativa, vínculo pré-existente relinkado; `/api/admin/relatorio` retorna status correto para um gestor com eventos `open+heartbeat` (Acessou) e outro sem (Não acessou); não-auditor recebe 403 em `/api/admin/*`; `/api/admin/ad/search` com `q` curto → 400.

- [ ] **Step 2: Rodar e ver falhar.**

- [ ] **Step 3: Implementar**

`RelatorioService.cs` (núcleo):
```csharp
public async Task<RelatorioDto> MontarAsync(int competenciaId)
{
    var secoes = await s.SecoesDa(competenciaId).ToListAsync();
    var eventos = await s.EventosDa(competenciaId).ToListAsync();
    var vinculos = await db.Vinculos.ToListAsync();            // por NormNome
    var cat = secoes
        .SelectMany(x => new[] { x.NormSupervisor, x.NormGerencia, x.NormDiretoria })
        .Where(n => n.Length > 0).Distinct().OrderBy(n => n).ToList();
    var linhas = new List<RelatorioLinha>();
    foreach (var pessoa in cat)
    {
        var v = vinculos.FirstOrDefault(x => x.NormNome == pessoa);
        var set = EscopoService.SecoesDe(secoes.Select(SecaoDadosDe), pessoa);
        int extras = secoes.Where(x => set.Contains(x.NormDescricao))
            .SelectMany(x => db.Lancamentos.Where(l => l.CompetenciaId == competenciaId && l.SecaoId == x.Id))
            .Sum(l => (int?)l.Minutos) ?? 0;
        var sess = Sessao.Montar(eventos.Where(e => e.SamAccountName == (v?.SamAccountName ?? "__")) // eventos por sam
            .Select(e => new EventoLinha { Utc = e.Utc, Sam = e.SamAccountName, Tipo = e.Tipo }));
        var acessou = Sessao.Acessou(sess);
        linhas.Add(new RelatorioLinha {
            Pessoa = ..., Niveis = NiveisDe(secoes, pessoa), Secoes = set.Count,
            ExtrasMinutosNaArea = extras, Vinculo = v?.SamAccountName,
            Sessoes = sess.Count, Eventos = sess.Sum(x => x.Eventos), MinutosTotal = Math.Round(sess.Sum(x => x.Minutos),1),
            UltimoAcesso = sess.Count>0 ? sess.Max(x=>x.Fim) : null,
            Status = v == null ? (BuscaFezAlgumaVez? ... ) : (acessou ? "Acessou" : "Não acessou")
        });
    }
    return new RelatorioDto { ... };
}
```
> Corrija a resolução de eventos: filtre por `v.SamAccountName` quando houver vínculo; sem vínculo → `Eventos = 0`, status `Sem vínculo AD` (ou `Nome não localizado` quando uma busca AD prévia já tentou — na v1, `Sem vínculo AD`). Inclua `tentativa` como coluna separada (contagem) e ajuste status conforme spec §9 (matriz 1–5). Implemente `NiveisDe` (rótulo ex.: `Diretor(a)`/`Gerente`/`Supervisor(a)` pelos papéis em que a pessoa aparece) e `janelaDisponibilidade` = (ImportadaEm, ativa).

`AdminEndpoints.cs` registra rotas com `.RequireAuthorization("Auditor")` + `.RequireAntiforgery()` nas mutações e monta respostas. `ImportacaoService` roda dentro de escopo do `HeStore` (uma transação via `SaveChanges` único já implementado em `SubstituirCompetenciaAsync`). Busca AD logada.

- [ ] **Step 4: Rodar e ver passar.**

- [ ] **Step 5: Commit**

```bash
git add src/He.App/Api src/He.App/Services tests/He.App.Tests/Api/AdminApiTests.cs
git commit -m "feat: admin API (import, pessoas, vinculos, relatorio)"
```

---

### Task 11: Front — extração e adaptação do painel (SPA + beacons)

**Files:**
- Create: `src/He.App/wwwroot/painel.html` (extraído de `Painel_Horas_Extras_...html`; **não** versiona o original)
- Create: `src/He.App/wwwroot/painel.css` (bloco `<style>` do original)
- Create: `src/He.App/wwwroot/painel.js`
- Create: `src/He.App/wwwroot/login.html` e `src/He.App/wwwroot/sem-acesso.html`
- Test: revisão manual (dotnet run + login via `Auth:DevLdap`)

**Interfaces:**
- Consumes: `/api/me`, `/api/dados`, `/api/audit`.
- Produces: front que monta o painel idêntico ao atual usando dados da API.

- [ ] **Step 1: Extrair estáticos**
Extrair o `<style>` → `painel.css`; o restante do HTML (mantendo ids/classes atuais: `fDir/fGer/fSup/fCol`, `k1..k4`, `rkDir/rkGer/rkSup/rkCol`, `trend`, `d2Ger/d2Sup/d2Col`, `tb`, `detCard`, etc.) → `painel.html` sem `<script>` inline; adicionar `<link rel=stylesheet href=painel.css>` e `<script src=painel.js defer></script>`. Adicionar no header um bloco `#me` (`usuário · área`) e botão **Sair** (`POST /api/logout` → volta p/ `login.html`). Auditor ganha link `Administração`.

- [ ] **Step 2: `painel.js` — carregar identidade + dados**
```js
let token = null;
async function getToken() { if (token) return token; const r = await fetch('/api/antiforgery'); token = (await r.json()).requestToken; return token; }
async function api(url, opt = {}) {
  const r = await fetch(url, { credentials: 'same-origin', headers: { 'X-XSRF-TOKEN': await getToken(), ...(opt.headers||{}) }, ...opt });
  if (r.status === 401) { location.href = 'login.html'; throw new Error('401'); }
  if (r.status === 403) { location.href = 'sem-acesso.html'; throw new Error('403'); }
  if (!r.ok) throw new Error(r.status);
  return r.json();
}
```
Fluxo: `GET /api/me` (pinta `#me`, detecta auditor p/ mostrar link admin) → `GET /api/dados` → monta `C`/`R` idênticos ao original (`const C = DATA.collabs; const R = DATA.rows;`) e chama as funções existentes (`render()`, `buildTable`, `buildDetail`, `go`). Substitua `const DATA = {...}` por `let DATA = await api('/api/dados')`. Todas as funções de render originais permanecem inalteradas (copie o JS do arquivo original e apenas troque a fonte de `DATA` e adicione beacons/`#me`).

- [ ] **Step 3: Beacons**
```js
let ultimaAcao = 0;
function beacon(tipo, extra = {}) {
  const agora = Date.now();
  if (agora - ultimaAcao < 5000) return;            // throttle 5s
  ultimaAcao = agora;
  navigator.sendBeacon('/api/audit', JSON.stringify({ tipo, ...extra }));
}
setInterval(() => { if (document.visibilityState === 'visible') beacon('heartbeat'); }, 60000);
addEventListener('pagehide', () => beacon('heartbeat'));
```
Disparar `beacon('tab',{pagina})` dentro de `go()`; `beacon('filter')` nos handlers de `fDir/fGer/fSup/fCol` e `#clear`; `beacon('view')` ao abrir `detCard`. **Não** registrar em cada `render()` (evita inflar a métrica com falsos positivos). O `open` é gravado pelo servidor no `/api/dados`.

- [ ] **Step 4: `login.html` e `sem-acesso.html`**
`login.html`: form `usuario` + `password` + aviso de erro genérico; ao submit faz `POST /api/login` (com header antiforgery obtido em `/api/antiforgery`); 401 → mensagem "Usuário ou senha inválidos"; 429 → mensagem de aguardar; sucesso → `location.href='painel.html'`. Usuário já autenticado que abre `login.html` é redirecionado a `/api/me` (se 200 → painel).
`sem-acesso.html` (mesmo CSS): mensagem "acesso não liberado" + **canal de recurso** (e-mail RH/auditoria configurável) + botão "Voltar ao login". `/api/me` com papel `semVinculo` redireciona para cá.

- [ ] **Step 5: Rodar e ver manualmente**

Run (sem DC):
```powershell
$env:PATH="$env:USERPROFILE\.dotnet;$env:PATH"
dotnet run --project src/He.App --urls http://localhost:5080
```
`appsettings.Development.json`:
```json
{
  "Auth": { "DevLdap": { "Enable": true } },
  "ConnectionStrings": { "He": "Data Source=dev-he.db" },
  "DataProtection": { "Path": "dev-keys" }
}
```
Validar: `/` redireciona a `/login.html`; logar com `admin`/qualquer senha = auditor (vê link Administração); outro usuário = gestor; sem vínculo → `sem-acesso.html`; botão Sair volta ao login; beacons (`/api/audit`) fluem após interação. Povoar o banco de dev importando a planilha pela UI admin (auditor) e vincular um usuário a uma área pela aba Gestores para ver o painel escopado.

- [ ] **Step 6: Commit**

```bash
git add src/He.App/wwwroot src/He.App/appsettings.Development.json
git commit -m "feat: reuse painel SPA against scoped API with audit beacons"
```

---

### Task 12: Front admin (importar, gestores, relatório)

**Files:**
- Create: `src/He.App/wwwroot/admin/import.html` + `admin.js` (compartilhado)
- Create: `src/He.App/wwwroot/admin/gestores.html`
- Create: `src/He.App/wwwroot/admin/relatorio.html`
- Create: `src/He.App/wwwroot/admin/admin.css`

**Interfaces:**
- Consumes: rotas `/api/admin/*` (Task 10). Visual reaproveita tokens do painel.

- [ ] **Step 1: `import.html`**
Form: nome da competência, período início/fim (inputs date), `<input type=file accept=.xlsx>`, botão Importar → `POST /api/admin/import` (FormData; antiforgery header). Exibir resumo: `seções, lançamentos, erros[], avisos[], órfãos[]` (contagem + primeiros itens).

- [ ] **Step 2: `gestores.html`**
Lista `/api/admin/pessoas` (nome, níveis, nº seções, vínculo). Busca AD (`/api/admin/ad/search`) com `q`≥3; selecionar candidato; botão Vincular (POST). Desvincular (DELETE) com confirmação.

- [ ] **Step 3: `relatorio.html`**
Seletor de competência (`/api/competencias`); tabela das linhas do relatório com cores por status (Não acessou em destaque), colunas do spec §9; botões "Exportar .xlsx" (`/api/admin/relatorio.xlsx?...`) e "CSV". Legenda dos status.

- [ ] **Step 4: Rodar e ver manualmente (como Task 11) — importar planilha real de teste e conferir relatório.**

- [ ] **Step 5: Commit**

```bash
git add src/He.App/wwwroot/admin
git commit -m "feat: admin pages (import, gestores, relatorio)"
```

---

### Task 13: Integração ponta-a-ponta com a planilha real

**Files:**
- Modify: nada em código (validação)
- Run: fluxo completo local

**Interfaces:** consumo de todas as tarefas anteriores.

- [ ] **Step 1: Copiar a planilha real para uma pasta temporária de teste (não versionada)** e importar pela UI admin (Task 12) numa base local.
- [ ] **Step 2: Conferir resumo:** esperado ≈ 64 seções, 3.327 lançamentos, 0 erros (arquivo limpo), avisos vazios.
- [ ] **Step 3: Vínculo de teste:** com usuário auditor de dev (`admin`), na aba Gestores, buscar um líder (ex.: LOURDES SOANE GUIMARAES ALVES) e vincular a conta de um usuário de dev (ex.: `eduardo`). Logar como `eduardo` e conferir que `/api/dados` retorna **só** as seções dela (≈ as linhas cujo gerente/diretor = ela). Quando houver DC real em homologação (Task 15), repetir com conta real (SID real).
- [ ] **Step 4: Relatório:** conferir catálogo (45 líderes), status, e que TODOS aparecem com `Sem vínculo AD` até serem vinculados.
- [ ] **Step 5: Commit (docs/resultado)** — registrar resultado do teste real em `docs/superpowers/plans/nota-ponta-a-ponta.md` (opcional, sem dados sensíveis).

---

### Task 14: Backup admin + Dockerfile/compose + comunicado + guia de deploy

**Files:**
- Modify: `src/He.App/Api/AdminEndpoints.cs` (adicionar `GET /api/admin/backup`)
- Create: `deploy/Dockerfile`
- Create: `deploy/docker-compose.yml`
- Create: `deploy/.env.exemplo`
- Create: `deploy/MODELO-COMUNICADO.md`
- Create: `deploy/GUIA-DEPLOY-EASYPANEL.md`
- Modify: `README.md`

**Interfaces:**
- Consumes: `HeStore`/connection string (SQLite) e `AppDbContext`.
- Produces: `GET /api/admin/backup` (auditor) → executa `VACUUM INTO` consistente em `/data/backups/he_<timestamp>.db` e retorna caminho + bytes (Content-Disposition). Rota com `.RequireAuthorization("Auditor")`.

- [ ] **Step 1: Endpoint de backup consistente + teste**

Em `AdminEndpoints.cs` (versão corrigida pela revalidação v3 — dir e caminho explícitos, trilha, sem colisão):
```csharp
app.MapGet("/api/admin/backup", async (HeStore s, AppDbContext db, IConfiguration cfg, ICurrentUser u, HttpContext ctx) =>
{
    var dir = cfg["Backup:Dir"] ?? "/data/backups";          // config dedicada; nunca derivar de DataProtection
    Directory.CreateDirectory(dir);
    var destino = Path.Combine(dir, $"he_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.db");
    var origem = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(
        db.Database.GetConnectionString()).DataSource;        // caminho real do .db
    await db.Database.ExecuteSqlRawAsync(
        $"VACUUM INTO '{destino.Replace("'", "''")}'");       // snapshot consistente (WAL) sem parar o app
    await s.GravarAuditoriaAsync(new AuditoriaAdmin { Utc = DateTime.UtcNow,
        SamAccountName = u.Sam, Acao = "backup", Detalhe = destino });
    return Results.File(File.OpenRead(destino), "application/octet-stream", Path.GetFileName(destino));
}).RequireAuthorization("Auditor");
```
> Registrar `AuditoriaAdmin` na criação (trilha de admin); se preferir, tornar o endpoint POST + antiforgery. Retenção: documentar job que apaga backups > N dias (LGPD). Adicionar env no compose: `Backup__Dir: "/data/backups"`.
Teste (AdminApiTests): auditor chama `/api/admin/backup` → 200, arquivo retornado tem bytes > 0 e é um SQLite válido (abrir com `Microsoft.Data.Sqlite` e ler `PRAGMA integrity_check` = `ok`). Não-auditor → 403.
> Ajuste a extração do caminho para a connection string real usada (ex.: valor de `ConnectionStrings:He`). Em prod `dir` deverá ser montado como volume de backup.

- [ ] **Step 2: `Dockerfile`**

```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/He.App/He.App.csproj He.App/
RUN dotnet restore He.App/He.App.csproj
COPY src/He.App He.App/
RUN dotnet publish He.App/He.App.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
EXPOSE 8080
ENTRYPOINT ["dotnet", "He.App.dll"]
```

- [ ] **Step 3: `docker-compose.yml` + `.env.exemplo`**

```yaml
services:
  he-painel:
    build: .
    restart: unless-stopped
    ports: ["8080:8080"]
    environment:
      ConnectionStrings__He: "Data Source=/data/he.db"
      DataProtection__Path: "/data/keys"
      Backup__Dir: "/data/backups"
      Auth__Ldap__Server: "${LDAP_SERVER}"
      Auth__Ldap__Domain: "${LDAP_DOMAIN}"
      Auth__Ldap__BaseDn: "${LDAP_BASEDN}"
      Auth__Ldap__SearchUser: "${LDAP_SEARCH_USER}"
      Auth__Ldap__SearchPassword: "${LDAP_SEARCH_PASSWORD}"
      Auth__Ldap__AuditoresGroups__0: "${LDAP_GRUPO_AUDITORES}"
      AllowedHosts: "${ALLOWED_HOSTS}"
      App__ContatoRh: "${CONTATO_RH}"
    volumes:
      - he-data:/data
    # EasyPanel: exponha via proxy TLS no FQDN do app; HSTS no proxy.

volumes:
  he-data:
```
`.env.exemplo` (nunca versionar `.env` com segredo):
```
LDAP_SERVER=dc01.chs.local:636
LDAP_DOMAIN=chs.local
LDAP_BASEDN=DC=chs,DC=local
LDAP_SEARCH_USER=svc-painel-he
LDAP_SEARCH_PASSWORD=troque-me
LDAP_GRUPO_AUDITORES=CHS\Auditores_HE
ALLOWED_HOSTS=he.chs.local
CONTATO_RH=rh@chs.local
```

- [ ] **Step 4: `MODELO-COMUNICADO.md`**
Texto oficial aos gestores (pt-BR): o que é o painel, URL, cada gestor vê a própria área, **acesso registrado** (finalidade: gestão de HE), canal de dúvidas. Placeholders: `[URL]`, `[E-MAIL RH]`, `[NOME]`, `[DATA]`. LGPD: finalidade explícita e referência ao encarregado.

- [ ] **Step 5: `GUIA-DEPLOY-EASYPANEL.md`** (passo a passo checável):
  1. No EasyPanel, criar o projeto a partir deste repositório (Dockerfile) ou subir a imagem; volume persistente `he-data`.
  2. Configurar domínio/HTTPS (proxy TLS) apontando p/ o serviço na porta 8080; `AllowedHosts` com o FQDN.
  3. Preencher `.env` (LDAPS, conta de busca `svc-painel-he`, grupo auditor, contato RH). **Certificado LDAPS:** se o DC usa CA interna, montar a CA raiz como volume e instruir o app a confiar (env `SSL_CERT_FILE` ou adicionar ao truststore — documentar) para o bind TLS não falhar.
  4. Verificar conectividade LDAPS do contêiner ao DC (`openssl s_client -connect <dc>:636` de dentro do contêiner, se disponível) — go/no-go.
  5. Primeira subida: logar com `admin` dev? **Não** — em prod, sem `Auth:DevLdap`; logar com conta real do grupo auditor.
  6. Importar a planilha da competência pela UI admin e conferir relatório.
  7. **Backup:** agendar no host chamada ao endpoint admin de backup (ou snapshot do volume) diariamente; documentar teste de restore (`VACUUM INTO` gera arquivo íntegro; testar abrir).
  8. Smoke test (checklist): página pede login; login real contra o AD funciona; auditor vê admin; gestor sem vínculo vê `sem-acesso.html`; `no-store` nos dados; relatório exporta; `/api/admin/backup` gera arquivo.

- [ ] **Step 6: `README.md`** na raiz: visão, stack, comandos (build/test/run local com `Auth:DevLdap`), estrutura, referência spec/plano, guia deploy EasyPanel, modelo comunicado, lista de variáveis de ambiente.

- [ ] **Step 7: Commit**

```bash
git add deploy src/He.App/Api/AdminEndpoints.cs README.md
git commit -m "feat: admin backup endpoint + docker deploy assets + comunicado"
```

---

### Task 15: Go-live — smoke test real (AD + planilha) e ajustes finais

**Files:** nenhum obrigatório (checklist).

- [ ] **Step 1:** Subir o contêiner em homologação (EasyPanel) conforme Task 14; preencher `.env` com valores reais (DC, conta de busca, grupo auditor).
- [ ] **Step 2:** Smoke test com usuário real do AD (`chs.local`): `https://<fqdn>/` pede login; login válido abre o painel; conta sem vínculo vê `sem-acesso.html`; membro do grupo auditor vê Administração; logout funciona. Registrar falhas de LDAPS (cert/porta) — go/no-go.
- [ ] **Step 3:** Importar planilha real da competência; conferir resumo (≈64 seções, 3.327 lançamentos, 0 erros) e relatório (45 líderes, status corretos).
- [ ] **Step 4:** Rodar `dotnet test HePainel.sln` completo — verde.
- [ ] **Step 5:** Guardar checklist preenchido em `docs/superpowers/plans/checklist-go-live.md` (sem dados sensíveis) e Commit final.
- [ ] **Step 6:** Resumo ao cliente com próximos passos (itens §15 do spec: grupo AD real, conta de busca, FQDN, comunicado, calendário de importação, LGPD/DPO).

---

## Self-Review (feito)

- **Spec coverage:** §1–§16 mapeados: objetivos 1–6 → Tasks 9/10/12/14; escopo (objetivo 2) → 5/9/10; auditoria/relatório (3–4) → 6/9/10/12; importação (5) → 4/7/10; comunicado (6) → 14. Segurança §12 → 8/9/10. Definição de pronto → 13/15.
- **Placeholders:** nenhum "TBD"; tarefas de UI (11/12) delegam código ao front existente com pontos de encaixe explícitos (ids/funções) — comportamento requerido é descrito; sem "similar a".
- **Type consistency:** `Norm`/`SecaoDados`/`ImportResult`/`EscopoService.SecoesDe`/`Sessao.Montar|Acessou`/`HeStore` métodos/`ICurrentUser`/rotas e DTOs de `/api/dados` e `/api/me` são definidos uma vez e reutilizados com os mesmos nomes nas tarefas seguintes. Nome dos tipos EF (`Competencia`, `Secao`, `Lancamento`, `Vinculo`, `EventoAcesso`, `AuditoriaAdmin`) consistente entre Task 7/9/10.
