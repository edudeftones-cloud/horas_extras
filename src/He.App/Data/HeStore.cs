using He.App.Domain;
using Microsoft.EntityFrameworkCore;

namespace He.App.Data;

public sealed class HeStore(AppDbContext db)
{
    public Task<Competencia?> AtivaAsync() => db.Competencias.FirstOrDefaultAsync(c => c.Ativa);
    public async Task<List<Competencia>> ListarAsync() => await db.Competencias.OrderByDescending(c => c.PeriodoInicio).ToListAsync();
    public Task<Competencia?> PorIdAsync(int id) => db.Competencias.FindAsync(id).AsTask();
    public Task<Competencia?> ResolverAsync(int? id) => id is null ? AtivaAsync() : PorIdAsync(id.Value);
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
        if (v == null) return;
        db.Vinculos.Remove(v);
        db.AuditoriaAdmin.Add(new AuditoriaAdmin { Utc = DateTime.UtcNow, SamAccountName = v.SamAccountName, Acao = "desvincular", Detalhe = $"norm={v.NormNome}; por={por}" });
        await db.SaveChangesAsync();
    }

    public async Task SubstituirCompetenciaAsync(CompetenciaDados d, string usuario)
    {
        await using var tx = await db.Database.BeginTransactionAsync();

        // Identidade da competência é só o Nome: PeriodoInicio/PeriodoFim são derivados dos
        // lançamentos reais (ver PlanilhaImportador), podem mudar levemente entre reimports
        // da mesma competência — casar também por período faria um reimport criar uma
        // competência duplicada em vez de atualizar a existente.
        var existentes = await db.Competencias.ToListAsync();
        var ex = existentes.FirstOrDefault(c => c.Nome == d.Nome);
        int id;
        if (ex == null)
        {
            // desativa as demais antes de inserir a nova (índice único parcial Ativa=1)
            foreach (var c in existentes) c.Ativa = false;
            if (db.ChangeTracker.HasChanges()) await db.SaveChangesAsync();
            var nova = new Competencia { Nome = d.Nome, PeriodoInicio = d.PeriodoInicio, PeriodoFim = d.PeriodoFim,
                ImportadaEm = DateTime.UtcNow, Ativa = true, UsuarioImportacao = usuario };
            db.Competencias.Add(nova);
            await db.SaveChangesAsync();
            id = nova.Id;
        }
        else
        {
            // refresh preserva o Id (auditoria/lançamentos antigos de fora da competência intactos).
            // Desativa as demais ANTES de ativar o alvo: o índice único parcial Ativa=1 é checado por
            // statement, então ativar primeiro + desativar no mesmo SaveChanges pode violá-lo
            // dependendo da ordem dos UPDATEs emitidos pelo EF.
            id = ex.Id;
            foreach (var c in existentes) if (c.Id != id && c.Ativa) c.Ativa = false;
            await db.SaveChangesAsync();
            ex.PeriodoInicio = d.PeriodoInicio; ex.PeriodoFim = d.PeriodoFim;
            ex.ImportadaEm = DateTime.UtcNow; ex.UsuarioImportacao = usuario; ex.Ativa = true;
            await db.SaveChangesAsync();
        }

        // substitui Seções/Lançamentos do Id (commita antes de reinserir para liberar o unique (CompetenciaId, NormDescricao))
        db.Lancamentos.RemoveRange(db.Lancamentos.Where(l => l.CompetenciaId == id));
        db.Secoes.RemoveRange(db.Secoes.Where(s => s.CompetenciaId == id));
        await db.SaveChangesAsync();

        foreach (var sd in d.Secoes)
            db.Secoes.Add(new Secao { CompetenciaId = id, Descricao = sd.Descricao, NormDescricao = sd.NormDescricao,
                Supervisor = sd.Supervisor, Gerencia = sd.Gerencia, Diretoria = sd.Diretoria,
                NormSupervisor = sd.NormSupervisor, NormGerencia = sd.NormGerencia, NormDiretoria = sd.NormDiretoria });
        await db.SaveChangesAsync();

        var secIds = new Dictionary<string, int>();
        foreach (var s in await db.Secoes.Where(x => x.CompetenciaId == id).ToListAsync())
            secIds[s.NormDescricao] = s.Id;

        foreach (var l in d.Lancamentos)
        {
            if (!secIds.TryGetValue(Texto.Norm(l.Secao), out var secaoId))
                throw new InvalidOperationException($"Lançamento de {l.Nome} (chapa {l.Chapa}) referencia seção ausente: '{l.Secao}'");
            db.Lancamentos.Add(new Lancamento { CompetenciaId = id, SecaoId = secaoId, Chapa = l.Chapa, Nome = l.Nome, Funcao = l.Funcao, Data = l.Data, Minutos = l.Minutos });
        }
        db.AuditoriaAdmin.Add(new AuditoriaAdmin { Utc = DateTime.UtcNow, SamAccountName = usuario, Acao = "importar", Detalhe = $"competenciaId={id}" });
        await db.SaveChangesAsync();

        await tx.CommitAsync();
    }

    public Task GravarEventoAsync(EventoAcesso ev) { db.EventosAcesso.Add(ev); return db.SaveChangesAsync(); }
    public Task GravarAuditoriaAsync(AuditoriaAdmin ev) { db.AuditoriaAdmin.Add(ev); return db.SaveChangesAsync(); }

    public Task<List<FolhaCompetencia>> ListarFolhaCompetenciasAsync()
        => db.FolhaCompetencias.OrderByDescending(c => c.Ano).ThenByDescending(c => c.Mes).ToListAsync();

    public IQueryable<FolhaLancamento> FolhaLancamentosDe(IReadOnlyCollection<int> ids)
        => db.FolhaLancamentos.Where(l => ids.Contains(l.FolhaCompetenciaId));

    /// Substitui (ou cria) a competência da folha pelo par (Ano, Mes), preservando o Id.
    public async Task<int> SubstituirFolhaAsync(FolhaDados d, string usuario)
    {
        await using var tx = await db.Database.BeginTransactionAsync();

        var ex = await db.FolhaCompetencias.FirstOrDefaultAsync(c => c.Ano == d.Ano && c.Mes == d.Mes);
        int id;
        if (ex == null)
        {
            var nova = new FolhaCompetencia
            {
                Nome = d.Nome, Ano = d.Ano, Mes = d.Mes,
                ImportadaEm = DateTime.UtcNow, UsuarioImportacao = usuario,
            };
            db.FolhaCompetencias.Add(nova);
            await db.SaveChangesAsync();
            id = nova.Id;
        }
        else
        {
            id = ex.Id;
            ex.Nome = d.Nome;
            ex.ImportadaEm = DateTime.UtcNow;
            ex.UsuarioImportacao = usuario;
            db.FolhaLancamentos.RemoveRange(db.FolhaLancamentos.Where(l => l.FolhaCompetenciaId == id));
            await db.SaveChangesAsync();
        }

        foreach (var l in d.Lancamentos)
            db.FolhaLancamentos.Add(new FolhaLancamento
            {
                FolhaCompetenciaId = id,
                Chapa = l.Chapa, Nome = l.Nome, Funcao = l.Funcao,
                Secao = l.Secao, NormSecao = Texto.Norm(l.Secao),
                Supervisor = l.Supervisor, NormSupervisor = Texto.Norm(l.Supervisor),
                Gerencia = l.Gerencia, NormGerencia = Texto.Norm(l.Gerencia),
                Diretoria = l.Diretoria, NormDiretoria = Texto.Norm(l.Diretoria),
                Evento = l.Evento, Horas = l.Horas, Valor = l.Valor,
            });
        db.AuditoriaAdmin.Add(new AuditoriaAdmin
        {
            Utc = DateTime.UtcNow, SamAccountName = usuario, Acao = "importar-folha",
            Detalhe = $"folhaCompetenciaId={id}; competencia={d.Nome}; lancamentos={d.Lancamentos.Count}",
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return id;
    }

    public async Task<bool> ExcluirFolhaCompetenciaAsync(int id, string usuario)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var comp = await db.FolhaCompetencias.FindAsync(id);
        if (comp is null) return false;

        db.FolhaLancamentos.RemoveRange(db.FolhaLancamentos.Where(l => l.FolhaCompetenciaId == id));
        db.FolhaCompetencias.Remove(comp);
        await db.SaveChangesAsync();

        db.AuditoriaAdmin.Add(new AuditoriaAdmin
        {
            Utc = DateTime.UtcNow, SamAccountName = usuario, Acao = "excluir-folha",
            Detalhe = $"folhaCompetenciaId={id}; competencia={comp.Nome}",
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return true;
    }
    public IQueryable<EventoAcesso> EventosDa(int cid) => db.EventosAcesso.Where(e => e.CompetenciaId == cid);

    /// Exclui uma competência e seus dados (seções, lançamentos e eventos). Se era a ativa,
    /// ativa a mais recente restante. Registra a operação na auditoria. false = não encontrada.
    public async Task<bool> ExcluirCompetenciaAsync(int id, string usuario)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var comp = await db.Competencias.FindAsync(id);
        if (comp is null) return false;

        var eraAtiva = comp.Ativa;
        var nome = comp.Nome;

        // EventoAcesso tem FK Restrict → remove os eventos da competência antes de excluí-la.
        db.EventosAcesso.RemoveRange(db.EventosAcesso.Where(e => e.CompetenciaId == id));
        db.Lancamentos.RemoveRange(db.Lancamentos.Where(l => l.CompetenciaId == id));
        db.Secoes.RemoveRange(db.Secoes.Where(s => s.CompetenciaId == id));
        // DivergenciaCompetencias tem FK Restrict → a divergência sai antes; seus lançamentos saem por cascata.
        db.DivergenciaCompetencias.RemoveRange(db.DivergenciaCompetencias.Where(d => d.CompetenciaId == id));
        db.Competencias.Remove(comp);
        await db.SaveChangesAsync();

        if (eraAtiva)
        {
            var proxima = await db.Competencias
                .OrderByDescending(c => c.PeriodoInicio).ThenByDescending(c => c.Id)
                .FirstOrDefaultAsync();
            if (proxima is not null) { proxima.Ativa = true; await db.SaveChangesAsync(); }
        }

        db.AuditoriaAdmin.Add(new AuditoriaAdmin
        {
            Utc = DateTime.UtcNow,
            SamAccountName = usuario,
            Acao = "excluir-competencia",
            Detalhe = $"competenciaId={id}; nome={nome}"
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return true;
    }

    public Task<List<Vinculo>> ListarVinculosAsync()
        => db.Vinculos.OrderBy(v => v.NormNome).ToListAsync();

    // Eventos de tentativa de login SEM sucesso (tipo "tentativa") a partir de um instante:
    // não têm CompetenciaId (acontecem antes do painel); alimentam a coluna "tentativas"
    // (= tentativas sem sucesso) do relatório. "login" bem-sucedido NÃO é tentativa (spec §9).
    public Task<List<EventoAcesso>> EventosLoginDesdeAsync(DateTime utc)
        => db.EventosAcesso
            .Where(e => e.Utc >= utc && e.Tipo == "tentativa")
            .OrderBy(e => e.Utc)
            .ToListAsync();

    public Task<DivergenciaCompetencia?> DivergenciaDaCompetenciaAsync(int competenciaId)
        => db.DivergenciaCompetencias.FirstOrDefaultAsync(d => d.CompetenciaId == competenciaId);

    public IQueryable<DivergenciaLancamento> DivergenciaLancamentosDe(int divCompId)
        => db.DivergenciaLancamentos.Where(l => l.DivergenciaCompetenciaId == divCompId);

    public Task<List<DivergenciaCompetencia>> ListarDivergenciaCompetenciasAsync()
        => db.DivergenciaCompetencias.OrderByDescending(d => d.PeriodoInicio).ToListAsync();

    public async Task<int> SubstituirDivergenciaAsync(DivergenciaDados d, int competenciaId, string usuario)
    {
        await using var tx = await db.Database.BeginTransactionAsync();

        var ex = await db.DivergenciaCompetencias.FirstOrDefaultAsync(c => c.CompetenciaId == competenciaId);
        int id;
        if (ex == null)
        {
            var nova = new DivergenciaCompetencia
            {
                Nome = d.Nome, PeriodoInicio = d.PeriodoInicio, PeriodoFim = d.PeriodoFim,
                ImportadaEm = DateTime.UtcNow, UsuarioImportacao = usuario,
                CompetenciaId = competenciaId,
            };
            db.DivergenciaCompetencias.Add(nova);
            await db.SaveChangesAsync();
            id = nova.Id;
        }
        else
        {
            id = ex.Id;
            ex.Nome = d.Nome;
            ex.PeriodoInicio = d.PeriodoInicio;
            ex.PeriodoFim = d.PeriodoFim;
            ex.ImportadaEm = DateTime.UtcNow;
            ex.UsuarioImportacao = usuario;
            db.DivergenciaLancamentos.RemoveRange(db.DivergenciaLancamentos.Where(l => l.DivergenciaCompetenciaId == id));
            await db.SaveChangesAsync();
        }

        foreach (var l in d.Lancamentos)
            db.DivergenciaLancamentos.Add(new DivergenciaLancamento
            {
                DivergenciaCompetenciaId = id,
                Chapa = l.Chapa, Nome = l.Nome, Secao = l.Secao, NormSecao = Texto.Norm(l.Secao),
                Funcao = l.Funcao, Horario = l.Horario, Turno = l.Turno, Intervalo = l.Intervalo,
                Supervisao = l.Supervisao, NormSupervisao = Texto.Norm(l.Supervisao),
                Gerencia = l.Gerencia, NormGerencia = Texto.Norm(l.Gerencia),
                DiaSemana = l.DiaSemana, Data = l.Data,
                Batida1 = l.Batida1, Batida2 = l.Batida2, Batida3 = l.Batida3, Batida4 = l.Batida4,
                HTrab = l.HTrab, ExtraAcima2h = l.ExtraAcima2h, Intrajornada = l.Intrajornada,
                Interjornada = l.Interjornada, Dias7SemFolga = l.Dias7SemFolga,
                BatidasIncluidas = l.BatidasIncluidas,
            });
        db.AuditoriaAdmin.Add(new AuditoriaAdmin
        {
            Utc = DateTime.UtcNow, SamAccountName = usuario, Acao = "importar-divergencia",
            Detalhe = $"divCompetenciaId={id}; competenciaId={competenciaId}; lancamentos={d.Lancamentos.Count}",
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return id;
    }

    public async Task<bool> ExcluirDivergenciaCompetenciaAsync(int id, string usuario)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var comp = await db.DivergenciaCompetencias.FindAsync(id);
        if (comp is null) return false;

        db.DivergenciaLancamentos.RemoveRange(db.DivergenciaLancamentos.Where(l => l.DivergenciaCompetenciaId == id));
        db.DivergenciaCompetencias.Remove(comp);
        await db.SaveChangesAsync();

        db.AuditoriaAdmin.Add(new AuditoriaAdmin
        {
            Utc = DateTime.UtcNow, SamAccountName = usuario, Acao = "excluir-divergencia",
            Detalhe = $"divCompetenciaId={id}; nome={comp.Nome}",
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return true;
    }
}
