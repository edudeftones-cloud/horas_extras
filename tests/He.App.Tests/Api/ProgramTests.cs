using System;
using Xunit;

public class ProgramTests
{
    private static readonly DateTimeOffset Agora = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

    private static string Carimbo(DateTimeOffset d) => d.ToString("O");

    [Fact]
    public void Emitido_ha_7h59_nao_expirada()
        => Assert.False(Program.Expirada(Carimbo(Agora.AddMinutes(-(8 * 60 - 1))), Agora));

    [Fact]
    public void Emitido_ha_8h01_expirada()
        => Assert.True(Program.Expirada(Carimbo(Agora.AddMinutes(-(8 * 60 + 1))), Agora));

    [Fact]
    public void Carimbo_invalido_trata_como_expirada()
        => Assert.True(Program.Expirada("nao-e-uma-data", Agora));

    [Fact]
    public void Carimbo_null_trata_como_expirada()
        => Assert.True(Program.Expirada(null, Agora));

    [Fact]
    public void Emitido_ha_exatamente_8h_nao_expirada()
        => Assert.False(Program.Expirada(Carimbo(Agora.AddMinutes(-8 * 60)), Agora));
}
