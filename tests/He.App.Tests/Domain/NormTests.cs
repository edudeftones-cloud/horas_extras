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
