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
    /// O Serilog exige retainedFileCountLimit >= 1 (lança na construção do sink), e
    /// GetValue&lt;int&gt; lança em valor não-numérico — daí a leitura como string.
    internal static int RetencaoDias(IConfiguration cfg, out string? aviso)
    {
        aviso = null;
        var bruto = cfg["Logs:RetencaoDias"];
        if (string.IsNullOrWhiteSpace(bruto))
            return RetencaoPadraoDias;
        if (!int.TryParse(bruto.Trim(), out var dias))
        {
            aviso = $"Logs:RetencaoDias não é um número ('{bruto}') — usando {RetencaoPadraoDias}.";
            return RetencaoPadraoDias;
        }
        if (dias < 1)
        {
            aviso = $"Logs:RetencaoDias deve ser >= 1 (recebido {dias}) — usando {RetencaoPadraoDias}.";
            return RetencaoPadraoDias;
        }
        return dias;
    }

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
