namespace He.App.Observabilidade;

/// Resolve a configuração do sink de arquivo do Serilog.
///
/// Toda falha aqui é degradação, nunca exceção: o sink é construído dentro do delegate do
/// UseSerilog, durante o build do host, então qualquer throw derruba a aplicação inteira por
/// causa de uma configuração de log. Retenção fora de faixa é corrigida para o default e
/// diretório sem permissão desliga só o arquivo — o console continua.
internal static class LogOpcoes
{
    internal const int RetencaoPadraoDias = 30;

    /// Retenção em dias, saneada. Valor ausente, não-numérico ou < 1 cai no default.
    /// O Serilog exige retainedFileCountLimit >= 1 e lança na construção do sink, que roda
    /// durante o build do host — por isso o valor nunca pode chegar lá bruto.
    internal static int RetencaoDias(IConfiguration cfg, out string? aviso)
        => ConfigSeguro.Inteiro(cfg, RetencaoPadraoDias, minimo: 1, out aviso, "Logs:RetencaoDias");

    /// Garante que o diretório existe E aceita escrita. CreateDirectory sozinho não basta:
    /// um diretório que já existe sem permissão de escrita (volume read-only, UID errado)
    /// passa e o Serilog descarta as escritas em silêncio. Por isso o arquivo-sentinela.
    internal static bool DiretorioUtilizavel(string dir, out string? erro)
    {
        erro = null;
        try
        {
            Directory.CreateDirectory(dir);
            var sentinela = Path.Combine(dir, ".he-log-write-test");
            File.WriteAllText(sentinela, "");
            File.Delete(sentinela);
            return true;
        }
        catch (Exception ex)
        {
            erro = ex.Message;
            return false;
        }
    }
}
