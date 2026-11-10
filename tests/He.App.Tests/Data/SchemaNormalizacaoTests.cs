using System;
using System.Linq;
using System.Threading.Tasks;
using He.App.Data;
using He.App.Domain;
using He.App.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

public class SchemaNormalizacaoTests
{
    // Valores gravados pela regra antiga de Texto.Norm (só dividia por ' '): NBSP no vínculo,
    // tab na seção. Simulados via SQL porque o código novo nunca mais os gravaria.
    [Fact]
    public async Task Startup_renormaliza_colunas_norm_gravadas_com_nbsp_e_tab()
    {
        await using var conn = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await conn.OpenAsync();
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;

        await using (var db = new AppDbContext(opts))
        {
            await db.Database.EnsureCreatedAsync();
            var store = new HeStore(db);
            await store.SubstituirCompetenciaAsync(new CompetenciaDados
            {
                Nome = "Set/2026",
                PeriodoInicio = new DateOnly(2026, 8, 20),
                PeriodoFim = new DateOnly(2026, 9, 19),
                Secoes = { new SecaoDados { Descricao = "SETOR UM", Supervisor = "ANA", Gerencia = "BIA", Diretoria = "CIDA" } },
                Lancamentos =
                {
                    new LancamentoDados
                    {
                        Chapa = "000101", Nome = "PAULO DA SILVA", Funcao = "F", Secao = "SETOR UM",
                        Data = new DateOnly(2026, 9, 1), Minutos = 60,
                    },
                },
            }, "admin");
            await store.VincularAsync("S-1-5-x-1", "paulo.ad", "Paulo da Silva", "PAULO DA SILVA", "admin");
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE \"Secoes\" SET \"NormDescricao\" = 'SETOR' || char(9) || 'UM'");
        }

        await using (var db = new AppDbContext(opts))
        {
            var reescritas = await SchemaNormalizacao.GarantirAsync(db, NullLogger.Instance);
            Assert.True(reescritas >= 2, $"esperava ao menos 2 reescritas, veio {reescritas}");
        }

        await using (var db = new AppDbContext(opts))
        {
            Assert.Equal("PAULO DA SILVA", (await db.Vinculos.SingleAsync()).NormNome);
            Assert.Equal("SETOR UM", (await db.Secoes.SingleAsync()).NormDescricao);

            // A resolução por SAM compara o NormNome do vínculo com o nome normalizado do
            // lançamento: só acha o titular se a coluna persistida estiver na regra nova.
            var resolucao = await new TitularService(db).ResolverAsync("paulo.ad", null);
            Assert.Equal(new[] { "000101" }, resolucao.Chapas);
            Assert.False(resolucao.Ambiguo);
        }

        // Idempotente: a segunda passada não reescreve nada.
        await using (var db = new AppDbContext(opts))
        {
            Assert.Equal(0, await SchemaNormalizacao.GarantirAsync(db, NullLogger.Instance));
        }
    }
}
