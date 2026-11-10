using System;
using System.Text.Json;
using System.Threading.Tasks;
using He.App.Data;
using He.App.Domain;
using He.App.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

public class EvolucaoServiceTests : IAsyncLifetime
{
    private SqliteConnection _conn = null!;
    private AppDbContext _db = null!;
    private HeStore _store = null!;

    public async Task InitializeAsync()
    {
        _conn = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await _conn.OpenAsync();
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options;
        _db = new AppDbContext(opts);
        await _db.Database.EnsureCreatedAsync();
        _store = new HeStore(_db);
    }

    public async Task DisposeAsync() { await _db.DisposeAsync(); await _conn.DisposeAsync(); }

    // Mesma pessoa gravada com zero à esquerda e sem: o KPI de colaboradores tem que contar 1,
    // igual ao agrupamento por colaborador (porChapa) que já junta as duas grafias.
    [Fact]
    public async Task Colaboradores_conta_grafias_com_e_sem_zero_como_uma_pessoa()
    {
        await _store.SubstituirFolhaAsync(new FolhaDados
        {
            Nome = "09/2026", Ano = 2026, Mes = 9,
            Lancamentos =
            {
                FolhaLinha("021975", "MARIA", 2m, 300m),
                FolhaLinha("21975", "MARIA", 1m, 150m),
                FolhaLinha("000101", "JOAO", 1m, 100m),
            },
        }, "admin");

        var resultado = await new EvolucaoService(_store).MontarAsync(null, null, null, null);

        Assert.NotNull(resultado);
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(resultado));
        var colaboradores = doc.RootElement.GetProperty("kpis").GetProperty("colaboradores").GetInt32();
        Assert.Equal(2, colaboradores);
    }

    private static FolhaLancamentoDados FolhaLinha(string chapa, string nome, decimal horas, decimal valor) => new()
    {
        Chapa = chapa, Nome = nome, Funcao = "AUXILIAR", Secao = "SETOR UM",
        Evento = "HE60", Horas = horas, Valor = valor,
    };
}
