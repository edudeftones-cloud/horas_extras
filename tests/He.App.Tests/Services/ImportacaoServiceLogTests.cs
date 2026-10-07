using He.App.Data;
using He.App.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace He.App.Tests.Services;

public class ImportacaoServiceLogTests : IAsyncLifetime
{
    private SqliteConnection _conn = null!;
    private AppDbContext _db = null!;

    public async Task InitializeAsync()
    {
        _conn = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await _conn.OpenAsync();
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options;
        _db = new AppDbContext(opts);
        await _db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _conn.DisposeAsync();
    }

    [Fact]
    public async Task ImportarAsync_arquivo_corrompido_loga_erro()
    {
        var store = new HeStore(_db);
        var logger = new FakeLogger<ImportacaoService>();
        var svc = new ImportacaoService(store, logger);

        using var stream = new MemoryStream(new byte[] { 0xFF, 0xFE });
        var res = await svc.ImportarAsync(stream, "Test", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), "test");

        Assert.False(res.Sucesso);
        Assert.Equal("Arquivo inválido ou corrompido.", res.Erro);
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Error);
    }
}

internal sealed class FakeLogger<T> : ILogger<T>
{
    public List<(LogLevel Level, string Message)> Entries { get; } = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        Entries.Add((logLevel, formatter(state, exception)));
    }
}
