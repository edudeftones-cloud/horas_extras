using System.Security.Cryptography;

namespace He.App.Services;

public interface ISalLgpd
{
    /// Sal do pseudônimo. Lança se não houver como obter um sal secreto e estável.
    string Valor { get; }
}

/// Fornece o sal usado no pseudônimo da anonimização.
///
/// Por que existe: `ANON-sha256(chapa)` sem sal é pseudonimização de fachada — chapa é um
/// número de 6 dígitos, então o espaço inteiro quebra por força bruta em segundos e o
/// "pseudônimo" volta a identificar a pessoa. O sal tem que ser secreto E estável: se mudar,
/// as linhas já anonimizadas deixam de agrupar com as novas.
///
/// De onde vem, em ordem:
///   1. `Lgpd:HashSalt`, se configurado — dá controle ao operador.
///   2. Arquivo no diretório do DataProtection (`/data/keys` em produção), gerado na primeira
///      vez. Esse diretório já é volume persistente e já guarda segredo da aplicação, então
///      não exige variável de ambiente nova — e variável nova esquecida no deploy seria
///      exatamente o modo de falha que quebra a estabilidade do pseudônimo.
///
/// Se nenhum dos dois funcionar, `Valor` lança: é melhor a anonimização falhar alto do que
/// gravar no banco um pseudônimo que não protege ninguém.
public sealed class SalLgpd : ISalLgpd
{
    private const string NomeArquivo = "lgpd-sal.bin";
    private readonly Lazy<string> _valor;

    public SalLgpd(IConfiguration cfg, ILogger<SalLgpd> logger)
        => _valor = new Lazy<string>(() => Resolver(cfg, logger));

    public string Valor => _valor.Value;

    private static string Resolver(IConfiguration cfg, ILogger<SalLgpd> logger)
    {
        var configurado = cfg["Lgpd:HashSalt"];
        if (!string.IsNullOrWhiteSpace(configurado))
            return configurado.Trim();

        var dir = cfg["DataProtection:Path"] ?? "/data/keys";
        var caminho = Path.Combine(dir, NomeArquivo);

        try
        {
            if (File.Exists(caminho))
            {
                var existente = File.ReadAllText(caminho).Trim();
                if (existente.Length >= 32)
                    return existente;

                // NÃO sobrescreve: gerar outro sal aqui destruiria em silêncio o segredo que
                // deu origem a todos os pseudônimos já gravados no banco, fragmentando os
                // agregados sem possibilidade de recuperar. Falha alto e deixa a decisão
                // (restaurar backup do arquivo ou aceitar a troca apagando-o) para o humano.
                throw new InvalidOperationException(
                    $"Sal LGPD em {caminho} está corrompido ou truncado ({existente.Length} caracteres, "
                    + "mínimo 32). NÃO foi substituído automaticamente: gerar outro invalidaria "
                    + "todos os pseudônimos já gravados. Restaure o arquivo a partir de backup ou, "
                    + "aceitando a perda de correlação, apague-o para que um novo seja gerado.");
            }

            Directory.CreateDirectory(dir);
            var novo = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            // Cria o arquivo vazio e restringe a permissão ANTES de escrever o segredo:
            // WriteAllText primeiro deixaria o sal legível por outros durante a janela até
            // o chmod.
            using (File.Create(caminho)) { }
            RestringirPermissoes(caminho, logger);
            File.WriteAllText(caminho, novo);
            logger.LogInformation("Sal LGPD gerado em {Caminho} (primeira execução).", caminho);
            return novo;
        }
        // O sal corrompido já lança com mensagem própria e acionável — não re-embrulhar,
        // senão o motivo real fica escondido numa InnerException.
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            logger.LogError(ex, "Não foi possível obter o sal LGPD em {Caminho}", caminho);
            throw new InvalidOperationException(
                $"Sal LGPD indisponível ({caminho}: {ex.Message}). Configure Lgpd:HashSalt ou "
                + "garanta que DataProtection:Path seja gravável — anonimizar sem sal estável "
                + "produz pseudônimo reversível por força bruta.", ex);
        }
    }

    /// 0600 onde o SO suporta. Em Windows não aplica (o ACL do diretório vale) e não é erro.
    private static void RestringirPermissoes(string caminho, ILogger<SalLgpd> logger)
    {
        if (OperatingSystem.IsWindows()) return;
        try
        {
            File.SetUnixFileMode(caminho, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Não foi possível restringir permissões de {Caminho}", caminho);
        }
    }
}
