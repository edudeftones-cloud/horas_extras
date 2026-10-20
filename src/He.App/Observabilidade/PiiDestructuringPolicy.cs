using System.Diagnostics.CodeAnalysis;
using He.App.Domain;
using Serilog.Core;
using Serilog.Events;

namespace He.App.Observabilidade;

/// Mascara campos pessoais quando uma entidade é logada por destructuring (`{@Entidade}`).
///
/// Estado em 2026-10-20: a auditoria de todos os call sites de log do projeto não encontrou
/// nenhum que passe entidade com PII — os logs atuais registram linha/coluna, nome de
/// competência, IDs e caminhos. Esta policy é **preventiva**, não remediativa: ela existe
/// para que um `logger.LogInformation("{@Lancamento}", l)` adicionado no futuro não vaze
/// nome de colaborador para `/data/logs/` sem ninguém perceber.
///
/// Limite importante: destructuring só alcança o objeto passado como parâmetro. String já
/// interpolada (`LogInformation($"...{nome}")`) não passa por aqui e vaza — por isso a
/// convenção de template com placeholder é obrigatória, e não só estilo.
///
/// `SamAccountName` e `Chapa` ficam legíveis de propósito: são o identificador de
/// correlação necessário para investigar incidente, e já constam da trilha de auditoria por
/// exigência legal. Mascará-los tornaria o log inútil sem ganho real de privacidade.
internal sealed class PiiDestructuringPolicy : IDestructuringPolicy
{
    private const string Mascara = "***";

    public bool TryDestructure(object value, ILogEventPropertyValueFactory factory,
        [NotNullWhen(true)] out LogEventPropertyValue? result)
    {
        result = value switch
        {
            Lancamento l => Estrutura(
                ("Id", l.Id), ("CompetenciaId", l.CompetenciaId), ("SecaoId", l.SecaoId),
                ("Chapa", l.Chapa), ("Nome", Mascara), ("Funcao", Mascara),
                ("Data", l.Data), ("Minutos", l.Minutos)),

            FolhaLancamento f => Estrutura(
                ("Id", f.Id), ("FolhaCompetenciaId", f.FolhaCompetenciaId),
                ("Chapa", f.Chapa), ("Nome", Mascara), ("Funcao", Mascara),
                ("Secao", f.Secao), ("Evento", f.Evento), ("Horas", f.Horas), ("Valor", f.Valor)),

            DivergenciaLancamento d => Estrutura(
                ("Id", d.Id), ("DivergenciaCompetenciaId", d.DivergenciaCompetenciaId),
                ("Chapa", d.Chapa), ("Nome", Mascara), ("Funcao", Mascara),
                ("Secao", d.Secao), ("Data", d.Data),
                // Horário contratual e marcações de ponto são o dado mais sensível da
                // tabela: a jornada individual da pessoa, minuto a minuto.
                ("Horario", Mascara), ("Batidas", Mascara), ("HTrab", Mascara),
                ("BatidasIncluidas", d.BatidasIncluidas)),

            // DTOs do import: carregam nome cru vindo da planilha, antes de qualquer
            // persistência. São o caminho mais provável de um log de depuração vazar PII.
            LancamentoDados ld => Estrutura(
                ("Chapa", ld.Chapa), ("Nome", Mascara), ("Funcao", Mascara),
                ("Secao", ld.Secao), ("Data", ld.Data), ("Minutos", ld.Minutos)),

            FolhaLancamentoDados fd => Estrutura(
                ("Chapa", fd.Chapa), ("Nome", Mascara), ("Funcao", Mascara),
                ("Secao", fd.Secao), ("Evento", fd.Evento), ("Horas", fd.Horas), ("Valor", fd.Valor)),

            DivergenciaLancamentoDados dd => Estrutura(
                ("Chapa", dd.Chapa), ("Nome", Mascara), ("Funcao", Mascara),
                ("Secao", dd.Secao), ("Data", dd.Data),
                ("Horario", Mascara), ("Batidas", Mascara)),

            Vinculo v => Estrutura(
                ("Id", v.Id), ("SamAccountName", v.SamAccountName),
                ("DisplayNameAD", Mascara), ("NormNome", Mascara),
                ("ObjectSid", Mascara), ("VinculadoEm", v.VinculadoEm)),

            EventoAcesso e => Estrutura(
                ("Id", e.Id), ("Utc", e.Utc), ("SamAccountName", e.SamAccountName),
                ("DisplayName", Mascara), ("Tipo", e.Tipo), ("Pagina", e.Pagina)),

            _ => null,
        };

        return result is not null;

        StructureValue Estrutura(params (string Nome, object? Valor)[] campos)
            => new(campos.Select(c => new LogEventProperty(c.Nome, factory.CreatePropertyValue(c.Valor))));
    }
}
