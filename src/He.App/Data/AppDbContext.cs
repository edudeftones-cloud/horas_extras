using He.App.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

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
    public DbSet<FolhaCompetencia> FolhaCompetencias => Set<FolhaCompetencia>();
    public DbSet<FolhaLancamento> FolhaLancamentos => Set<FolhaLancamento>();
    public DbSet<DivergenciaCompetencia> DivergenciaCompetencias => Set<DivergenciaCompetencia>();
    public DbSet<DivergenciaLancamento> DivergenciaLancamentos => Set<DivergenciaLancamento>();
    public DbSet<SecaoBase> SecoesBase => Set<SecaoBase>();
    public DbSet<Titular> Titulares => Set<Titular>();
    public DbSet<AcessoManual> AcessosManuais => Set<AcessoManual>();
    public DbSet<TitularExcluidoManual> TitularesExcluidosManual => Set<TitularExcluidoManual>();
    public DbSet<BaseGestorImportacao> BaseGestorImportacoes => Set<BaseGestorImportacao>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // O SQLite perde o DateTimeKind ao ler. Marcamos como UTC para serializar com 'Z',
        // e o navegador converte para o fuso local (ex.: UTC-4) em vez de exibir a hora UTC.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Competencia>().Property(x => x.Nome).HasMaxLength(80).IsRequired();
        // Nome é a identidade da competência (PeriodoInicio/Fim são derivados dos lançamentos,
        // não fazem parte da chave — ver HeStore.SubstituirCompetenciaAsync).
        b.Entity<Competencia>().HasIndex(x => x.Nome).IsUnique();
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
        b.Entity<FolhaCompetencia>().Property(x => x.Nome).HasMaxLength(10).IsRequired();
        b.Entity<FolhaCompetencia>().HasIndex(x => new { x.Ano, x.Mes }).IsUnique();
        b.Entity<FolhaLancamento>().Property(x => x.Chapa).HasMaxLength(20);
        b.Entity<FolhaLancamento>().HasIndex(x => new { x.FolhaCompetenciaId, x.Chapa });
        b.Entity<FolhaLancamento>().HasIndex(x => new { x.FolhaCompetenciaId, x.NormSecao });
        b.Entity<FolhaLancamento>().HasOne<FolhaCompetencia>().WithMany().HasForeignKey(x => x.FolhaCompetenciaId)
            .OnDelete(DeleteBehavior.Cascade);
        b.Entity<DivergenciaCompetencia>().Property(x => x.Nome).HasMaxLength(80).IsRequired();
        b.Entity<DivergenciaCompetencia>().HasIndex(x => x.CompetenciaId);
        b.Entity<DivergenciaCompetencia>().HasOne<Competencia>().WithMany().HasForeignKey(x => x.CompetenciaId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<DivergenciaLancamento>().Property(x => x.Chapa).HasMaxLength(20);
        b.Entity<DivergenciaLancamento>().HasIndex(x => new { x.DivergenciaCompetenciaId, x.NormSecao });
        b.Entity<SecaoBase>().HasIndex(x => x.Codigo).IsUnique();
        b.Entity<Titular>().HasIndex(x => x.NormNome);
        b.Entity<AcessoManual>().HasIndex(x => x.NormNome);
        b.Entity<TitularExcluidoManual>().HasIndex(x => x.ChaveChapa);
        b.Entity<DivergenciaLancamento>().HasOne<DivergenciaCompetencia>().WithMany().HasForeignKey(x => x.DivergenciaCompetenciaId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

/// Grava o DateTime como está (sempre UTC no app) e o lê de volta marcado como UTC,
/// para que a serialização JSON emita o sufixo 'Z'.
internal sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
    {
    }
}
