using System.IO.Compression;
using Microsoft.AspNetCore.Http;

namespace He.App.Api;

/// Defesa contra zip bomb no upload de .xlsx. Duas passadas:
///
/// 1. Metadados do diretório central (barato): soma dos tamanhos declarados e razão de
///    compressão por entrada. Rejeita o caso comum sem descomprimir nada.
/// 2. Bytes reais: lê cada entrada até o fim contando o descomprimido de verdade. Os
///    metadados são controlados pelo arquivo enviado, então sozinhos não bastam.
///
/// O custo da passada 2 é limitado pelo teto de upload (50 MB comprimidos).
internal static class ValidadorPacoteXlsx
{
    internal const long MaxDescomprimidoBytes = 200_000_000;
    internal const long MaxRazaoCompressao = 100;
    internal const string ErroDescomprimidoExcedido =
        "Arquivo excede o limite de 200 MB descompactado.";
    internal const string ErroRazaoCompressao =
        "Arquivo rejeitado: taxa de compressão suspeita no conteúdo descompactado.";
    internal const string ErroEstruturaZip =
        "Arquivo não é um .xlsx válido (estrutura ZIP corrompida).";

    private const int TamanhoBuffer = 81_920;

    internal static async Task<string?> ValidarAsync(IFormFile arquivo)
    {
        using var fluxo = arquivo.OpenReadStream();
        return await ValidarFluxoAsync(fluxo, MaxDescomprimidoBytes);
    }

    internal static async Task<string?> ValidarFluxoAsync(Stream fluxo, long limite)
    {
        ZipArchive pacote;
        try
        {
            pacote = new ZipArchive(fluxo, ZipArchiveMode.Read, leaveOpen: true);
        }
        // Stream menor que o diretório central mínimo (22 bytes) faz o ZipArchive buscar uma
        // posição negativa: ArgumentOutOfRangeException, não InvalidDataException.
        catch (Exception ex) when (ex is InvalidDataException or ArgumentOutOfRangeException)
        {
            return ErroEstruturaZip;
        }

        using (pacote)
        {
            try
            {
                return VerificarMetadados(pacote.Entries, limite)
                       ?? await ContarBytesAsync(pacote, limite);
            }
            catch (InvalidDataException)
            {
                return ErroEstruturaZip;
            }
        }
    }

    internal static string? VerificarMetadados(IEnumerable<ZipArchiveEntry> entradas, long limite)
    {
        long totalDeclarado = 0;
        foreach (var entrada in entradas)
        {
            if (entrada.Length < 0 || entrada.CompressedLength < 0)
                return ErroEstruturaZip;
            totalDeclarado += entrada.Length;
            if (totalDeclarado > limite)
                return ErroDescomprimidoExcedido;
            if (RazaoCompressaoAbsurda(entrada))
                return ErroRazaoCompressao;
        }
        return null;
    }

    internal static async Task<string?> ContarBytesAsync(ZipArchive pacote, long limite)
    {
        var buffer = new byte[TamanhoBuffer];
        long total = 0;
        foreach (var entrada in pacote.Entries)
        {
            await using var fluxo = entrada.Open();
            while (true)
            {
                var lidos = await fluxo.ReadAsync(buffer);
                if (lidos == 0)
                    break;
                total += lidos;
                if (total > limite)
                    return ErroDescomprimidoExcedido;
            }
        }
        return null;
    }

    private static bool RazaoCompressaoAbsurda(ZipArchiveEntry entrada)
    {
        // Entrada que declara bytes descomprimidos sem nenhum byte comprimido não é válida.
        if (entrada.CompressedLength == 0)
            return entrada.Length > 0;
        return entrada.Length / entrada.CompressedLength > MaxRazaoCompressao;
    }
}
