using He.App.Data;
using Microsoft.EntityFrameworkCore;

namespace He.App.Services;

/// Purga de dados além do prazo de retenção (LGPD: limitação temporal do tratamento).
///
/// Alcança `EventoAcesso` e `AuditoriaAdmin` — os dois crescem sem limite e guardam
/// identificador pessoal. Lançamentos de horas NÃO entram aqui: são o objeto do contrato
/// de trabalho e têm prazo próprio (prescrição trabalhista), que é decisão de negócio.
public sealed class RetencaoService(AppDbContext db, ILogger<RetencaoService> logger)
{
    /// Prefixo das ações de atendimento a direito do titular, isentas do purge.
    internal const string PrefixoLgpd = "lgpd-";


    public async Task<(int eventos, int auditoria)> PurgarAsync(int dias, CancellationToken ct = default)
    {
        // Guard explícito: `dias <= 0` significaria "apagar tudo, inclusive hoje". Uma
        // configuração errada não pode virar perda total de trilha em silêncio.
        if (dias < 1)
            throw new ArgumentOutOfRangeException(nameof(dias), dias,
                "Retenção deve ser de pelo menos 1 dia (0 ou negativo apagaria a trilha inteira).");

        var corte = DateTime.UtcNow.AddDays(-dias);

        // ExecuteDeleteAsync: purga de milhares de linhas não deve materializar entidade
        // nem carregar o change tracker.
        var eventos = await db.EventosAcesso.Where(e => e.Utc < corte).ExecuteDeleteAsync(ct);

        // A trilha das operações LGPD (`lgpd-export`, `lgpd-anonimizar`) NÃO é purgada: ela
        // é a prova de que o direito do titular foi atendido, e a LGPD exige que o
        // controlador consiga demonstrar isso. Purgar a prova de uma eliminação junto com o
        // resto da trilha deixaria a operação indefensável numa fiscalização — prazo próprio
        // para esses registros é decisão do DPO (ver docs/PRIVACY.md §4).
        var auditoria = await db.AuditoriaAdmin
            .Where(a => a.Utc < corte && !a.Acao.StartsWith(PrefixoLgpd))
            .ExecuteDeleteAsync(ct);

        logger.LogInformation(
            "Purge LGPD: {Eventos} eventos e {Auditoria} registros de auditoria removidos, retenção {Dias} dias",
            eventos, auditoria, dias);

        return (eventos, auditoria);
    }

    /// Intervalo até o próximo horário-alvo em UTC.
    ///
    /// Função pura (testável) e calculada a cada ciclo, em vez de um `Task.Delay` fixo de
    /// 24h: com intervalo fixo o horário da purga deriva a cada restart do contêiner, e
    /// acabaria caindo em horário de uso.
    internal static TimeSpan AteProximaHora(DateTime agoraUtc, int horaAlvo)
    {
        var hoje = new DateTime(agoraUtc.Year, agoraUtc.Month, agoraUtc.Day, horaAlvo, 0, 0, DateTimeKind.Utc);
        var alvo = agoraUtc < hoje ? hoje : hoje.AddDays(1);
        return alvo - agoraUtc;
    }
}
