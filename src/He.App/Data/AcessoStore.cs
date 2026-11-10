using He.App.Domain;
using Microsoft.EntityFrameworkCore;

namespace He.App.Data;

/// Persistência da base de gestores do RH, dos titulares e dos acessos manuais.
/// Toda escrita grava trilha em AuditoriaAdmin.
public enum ResultadoReativacao { NaoEncontrado, DesligadoPeloRh, Reativado }

public sealed class AcessoStore(AppDbContext db)
{
    private const string SituacaoDesligado = "Desligado";

    public async Task<FontesEscopo> FontesAsync() => new(
        await db.SecoesBase.AsNoTracking().ToListAsync(),
        await db.Titulares.AsNoTracking().ToListAsync(),
        await db.AcessosManuais.AsNoTracking().ToListAsync());

    public Task<BaseGestorImportacao?> UltimaImportacaoAsync()
        => db.BaseGestorImportacoes.OrderByDescending(i => i.Id).FirstOrDefaultAsync();

    public async Task SubstituirBaseAsync(BaseGestorDados d, string usuario, string arquivo)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var manuais = await ExcluidosManualAsync();
        await db.Titulares.ExecuteDeleteAsync();
        await db.SecoesBase.ExecuteDeleteAsync();
        db.SecoesBase.AddRange(d.Secoes.Select(s => new SecaoBase
            { Codigo = s.Codigo, Descricao = s.Descricao, NormDescricao = s.NormDescricao, Nivel = s.Nivel }));
        db.Titulares.AddRange(d.Titulares.Select(t => new Titular
        {
            Chapa = t.Chapa, Nome = t.Nome, NormNome = t.NormNome, CodigoSecao = t.CodigoSecao,
            DescricaoSecao = t.DescricaoSecao, Funcao = t.Funcao, Situacao = t.Situacao,
            Excluido = t.Excluido || manuais.Any(m => m.Corresponde(t))
        }));
        db.BaseGestorImportacoes.Add(new BaseGestorImportacao
        {
            ImportadaEm = DateTime.UtcNow, Usuario = usuario, Arquivo = arquivo,
            Secoes = d.Secoes.Count, Titulares = d.Titulares.Count
        });
        Auditar(usuario, "importar-base-gestores", $"arquivo={arquivo}; secoes={d.Secoes.Count}; titulares={d.Titulares.Count}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task<bool> ExcluirTitularAsync(int id, string por)
    {
        var t = await db.Titulares.FindAsync(id);
        if (t is null) return false;
        t.Excluido = true;
        await GravarExclusaoManualAsync(t, por);
        Auditar(por, "excluir-titular", $"norm={t.NormNome}; secao={t.CodigoSecao}");
        await db.SaveChangesAsync();
        return true;
    }

    /// Reativa um titular excluído a mão: remove as exclusões manuais que o alcançam e devolve o
    /// acesso. Desligamento vindo do RH não é revertido aqui — só a base do RH pode fazê-lo.
    public async Task<ResultadoReativacao> ReativarTitularAsync(int id, string por)
    {
        var t = await db.Titulares.FindAsync(id);
        if (t is null) return ResultadoReativacao.NaoEncontrado;
        if (t.Situacao == SituacaoDesligado) return ResultadoReativacao.DesligadoPeloRh;

        var manuais = await db.TitularesExcluidosManual.ToListAsync();
        var removidas = manuais.Where(m => m.Corresponde(t)).ToList();
        db.TitularesExcluidosManual.RemoveRange(removidas);
        t.Excluido = false;
        Auditar(por, "reativar-titular", $"norm={t.NormNome}; secao={t.CodigoSecao}; exclusoesRemovidas={removidas.Count}");
        await db.SaveChangesAsync();
        return ResultadoReativacao.Reativado;
    }

    public Task<List<TitularExcluidoManual>> ExcluidosManualAsync()
        => db.TitularesExcluidosManual.AsNoTracking().ToListAsync();

    private async Task GravarExclusaoManualAsync(Titular t, string por)
    {
        var chave = Texto.ChaveChapa(t.Chapa);
        var jaGravada = await db.TitularesExcluidosManual
            .AnyAsync(m => m.ChaveChapa == chave && m.NormNome == t.NormNome);
        if (!jaGravada)
            db.TitularesExcluidosManual.Add(TitularExcluidoManual.DeTitular(t, DateTime.UtcNow, por));
    }

    public Task<List<AcessoManual>> ListarAcessosAsync()
        => db.AcessosManuais.AsNoTracking().OrderByDescending(a => a.Id).ToListAsync();

    public async Task<AcessoManual> CriarAcessoAsync(AcessoManual a, string por)
    {
        a.CriadoEm = DateTime.UtcNow;
        a.CriadoPor = por;
        db.AcessosManuais.Add(a);
        Auditar(por, "conceder-acesso",
            $"norm={a.NormNome}; secoes={a.Secoes}; subordinadas={a.IncluiSubordinadas}; ate={a.ValidoAte?.ToString("yyyy-MM-dd") ?? "-"}; motivo={a.Motivo}");
        await db.SaveChangesAsync();
        return a;
    }

    public async Task<bool> ExcluirAcessoAsync(int id, string por)
    {
        var a = await db.AcessosManuais.FindAsync(id);
        if (a is null) return false;
        db.AcessosManuais.Remove(a);
        Auditar(por, "revogar-acesso", $"norm={a.NormNome}; secoes={a.Secoes}");
        await db.SaveChangesAsync();
        return true;
    }

    /// Vincula SID→pessoa. false = SID ou nome já vinculado (índices únicos). O contexto é
    /// limpo na falha para não contaminar os próximos itens de um lote.
    public async Task<bool> TentarVincularAsync(string sid, string sam, string display, string norm, string por)
    {
        db.Vinculos.Add(new Vinculo
        {
            ObjectSid = sid, SamAccountName = sam, DisplayNameAD = display, NormNome = norm,
            VinculadoEm = DateTime.UtcNow, VinculadoPor = por
        });
        db.AuditoriaAdmin.Add(new AuditoriaAdmin
            { Utc = DateTime.UtcNow, SamAccountName = sam, Acao = "vincular", Detalhe = $"norm={norm}; por={por}" });
        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    private void Auditar(string sam, string acao, string detalhe)
        => db.AuditoriaAdmin.Add(new AuditoriaAdmin { Utc = DateTime.UtcNow, SamAccountName = sam, Acao = acao, Detalhe = detalhe });
}
