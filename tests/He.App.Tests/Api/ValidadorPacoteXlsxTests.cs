using System;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using He.App.Api;
using Xunit;

public class ValidadorPacoteXlsxTests
{
    private const string ErroDescomprimido = "Arquivo excede o limite de 200 MB descompactado.";
    private const string ErroRazao = "Arquivo rejeitado: taxa de compressão suspeita no conteúdo descompactado.";
    private const string ErroEstrutura = "Arquivo não é um .xlsx válido (estrutura ZIP corrompida).";

    [Fact]
    public async Task Zip_valido_pequeno_passa()
    {
        using var zip = ZipCom("xl/planilha.xml", AleatorioDeTamanho(10_000), CompressionLevel.Optimal);

        Assert.Null(await ValidadorPacoteXlsx.ValidarFluxoAsync(zip, ValidadorPacoteXlsx.MaxDescomprimidoBytes));
    }

    [Fact]
    public async Task Bytes_que_nao_sao_zip_sao_rejeitados_com_erro_de_estrutura()
    {
        using var ms = new MemoryStream(new byte[] { 0x50, 0x4B, 0x03, 0x04, 1, 2, 3, 4, 5, 6, 7, 8 });

        Assert.Equal(ErroEstrutura, await ValidadorPacoteXlsx.ValidarFluxoAsync(ms, ValidadorPacoteXlsx.MaxDescomprimidoBytes));
    }

    [Fact]
    public async Task Stream_menor_que_um_zip_minimo_e_erro_de_estrutura()
    {
        using var ms = new MemoryStream(new byte[] { 0x50, 0x4B, 0x03, 0x04 });

        Assert.Equal(ErroEstrutura, await ValidadorPacoteXlsx.ValidarFluxoAsync(ms, ValidadorPacoteXlsx.MaxDescomprimidoBytes));
    }

    [Fact]
    public async Task Razao_de_compressao_absurda_e_rejeitada_pelos_metadados()
    {
        using var zip = ZipCom("xl/bomba.bin", new byte[5_000_000], CompressionLevel.SmallestSize);

        Assert.Equal(ErroRazao, await ValidadorPacoteXlsx.ValidarFluxoAsync(zip, ValidadorPacoteXlsx.MaxDescomprimidoBytes));
    }

    [Fact]
    public async Task Conteudo_real_acima_do_limite_e_contado_sem_confiar_nos_metadados()
    {
        // Conteúdo incompressível: a razão é ~1, então só a contagem de bytes reais pode pegar.
        using var zip = ZipCom("xl/grande.bin", AleatorioDeTamanho(1_000_000), CompressionLevel.NoCompression);

        Assert.Equal(ErroDescomprimido, await ValidadorPacoteXlsx.ContarBytesAsync(
            new ZipArchive(zip, ZipArchiveMode.Read), limite: 512_000));
    }

    [Fact]
    public async Task Conteudo_dentro_do_limite_passa_na_contagem_de_bytes()
    {
        using var zip = ZipCom("xl/pequeno.bin", AleatorioDeTamanho(100_000), CompressionLevel.NoCompression);

        Assert.Null(await ValidadorPacoteXlsx.ContarBytesAsync(
            new ZipArchive(zip, ZipArchiveMode.Read), limite: 512_000));
    }

    private static byte[] AleatorioDeTamanho(int tamanho)
    {
        var bytes = new byte[tamanho];
        new Random(7).NextBytes(bytes);
        return bytes;
    }

    private static MemoryStream ZipCom(string nome, byte[] conteudo, CompressionLevel nivel)
    {
        var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        using (var entrada = zip.CreateEntry(nome, nivel).Open())
            entrada.Write(conteudo);
        ms.Position = 0;
        return ms;
    }
}
