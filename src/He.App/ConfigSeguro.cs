namespace He.App;

/// Leitura de configuração numérica que nunca lança.
///
/// `IConfiguration.GetValue&lt;int&gt;` lança `InvalidOperationException` quando o valor existe
/// mas não é numérico (`Backup__IntervaloHoras=24h`, `Logs__RetencaoDias=` vazio). Nos dois
/// lugares onde isso aparece no projeto o estrago passa longe de "log errado":
///
/// - no delegate do `UseSerilog`, a exceção acontece durante o build do host e o app não sobe;
/// - no topo de um `BackgroundService`, ela falha o serviço e o comportamento padrão do
///   .NET 8+ (`BackgroundServiceExceptionBehavior.StopHost`) derruba a aplicação inteira.
///
/// Ou seja: um erro de digitação numa variável de ambiente tira o painel do ar. Aqui o valor
/// inválido vira o default e um aviso, que o chamador loga no startup.
internal static class ConfigSeguro
{
    /// Primeiro valor utilizável entre `chaves`, saneado. Devolve `padrao` quando nenhuma
    /// chave está preenchida, quando o valor não é numérico, ou quando é menor que `minimo`.
    ///
    /// Aceitar várias chaves resolve o caso de renomear uma configuração sem quebrar quem já
    /// tem a antiga no ambiente: passa-se a nova primeiro e a legada em seguida.
    internal static int Inteiro(IConfiguration cfg, int padrao, int minimo, out string? aviso,
        params string[] chaves)
    {
        aviso = null;
        foreach (var chave in chaves)
        {
            var bruto = cfg[chave];
            if (string.IsNullOrWhiteSpace(bruto)) continue;

            if (!int.TryParse(bruto.Trim(), out var valor))
            {
                aviso = $"{chave} não é um número ('{bruto}') — usando {padrao}.";
                return padrao;
            }
            if (valor < minimo)
            {
                aviso = $"{chave} deve ser >= {minimo} (recebido {valor}) — usando {padrao}.";
                return padrao;
            }
            return valor;
        }
        return padrao;
    }
}
