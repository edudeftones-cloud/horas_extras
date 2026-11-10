using Xunit;
using He.App.Domain;

public class TextoTests
{
    [Theory]
    [InlineData("JOAO DA\tSILVA", "JOAO DA SILVA")]
    [InlineData("JOAO DA SILVA", "JOAO DA SILVA")]
    [InlineData("JOAO\r\nDA SILVA", "JOAO DA SILVA")]
    public void Norm_trata_nbsp_e_tab_como_espaco(string entrada, string esperado)
        => Assert.Equal(esperado, Texto.Norm(entrada));

    [Theory]
    [InlineData("021975", "21975")]
    [InlineData("21975", "21975")]
    [InlineData(" 021975 ", "21975")]
    [InlineData("000", "0")]
    [InlineData("0", "0")]
    [InlineData(" ", "")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void ChaveChapa_ignora_zeros_a_esquerda_e_espacos(string? entrada, string esperado)
        => Assert.Equal(esperado, Texto.ChaveChapa(entrada));

    [Fact]
    public void ChaveChapa_de_grafias_com_e_sem_zero_coincide()
        => Assert.Equal(Texto.ChaveChapa("021975"), Texto.ChaveChapa("21975"));
}
