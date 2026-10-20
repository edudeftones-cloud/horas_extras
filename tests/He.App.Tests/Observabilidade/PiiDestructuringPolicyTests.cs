using System;
using System.Collections.Generic;
using System.Linq;
using He.App.Domain;
using He.App.Observabilidade;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace He.App.Tests.Observabilidade;

public class PiiDestructuringPolicyTests
{
    [Fact]
    public void Lancamento_sai_sem_nome_e_com_chapa_legivel()
    {
        var l = new Lancamento
        {
            Id = 7, CompetenciaId = 1, SecaoId = 2,
            Chapa = "000101", Nome = "PAULO DA SILVA", Funcao = "ENFERMEIRO",
            Data = new DateOnly(2026, 9, 17), Minutos = 90,
        };

        var props = Capturar("{@Lancamento}", l);

        Assert.DoesNotContain("PAULO DA SILVA", props);
        Assert.DoesNotContain("ENFERMEIRO", props);
        // Chapa fica: é o identificador de correlação para investigar incidente, e já
        // consta da trilha de auditoria por exigência legal.
        Assert.Contains("000101", props);
        Assert.Contains("90", props);
    }

    [Fact]
    public void Vinculo_sai_sem_display_name_e_sem_sid_mas_com_sam()
    {
        var v = new Vinculo
        {
            Id = 1, ObjectSid = "S-1-5-21-x-3001", SamAccountName = "paulo.ad",
            DisplayNameAD = "Paulo da Silva", NormNome = "PAULO DA SILVA",
            VinculadoEm = DateTime.UtcNow, VinculadoPor = "admin",
        };

        var props = Capturar("{@Vinculo}", v);

        Assert.DoesNotContain("Paulo da Silva", props);
        Assert.DoesNotContain("S-1-5-21-x-3001", props);
        Assert.Contains("paulo.ad", props);
    }

    [Fact]
    public void EventoAcesso_sai_sem_display_name()
    {
        var e = new EventoAcesso
        {
            Id = 3, Utc = DateTime.UtcNow, SamAccountName = "paulo.ad",
            DisplayName = "Paulo da Silva", Tipo = "login", Pagina = "/index.html", Recorte = "",
        };

        var props = Capturar("{@Evento}", e);
        Assert.DoesNotContain("Paulo da Silva", props);
        Assert.Contains("login", props);
    }

    [Fact]
    public void DivergenciaLancamento_sai_sem_nome_e_sem_horario()
    {
        var d = new DivergenciaLancamento
        {
            Id = 5, DivergenciaCompetenciaId = 1, Chapa = "000101",
            Nome = "PAULO DA SILVA", Funcao = "ENFERMEIRO", Secao = "SETOR UM",
            Data = new DateOnly(2026, 9, 17), Horario = "19:00|07:00",
            ExtraAcima2h = "09:39", BatidasIncluidas = 2,
        };

        var props = Capturar("{@Divergencia}", d);
        Assert.DoesNotContain("PAULO DA SILVA", props);
        Assert.DoesNotContain("19:00|07:00", props);   // jornada individual é dado pessoal
        Assert.Contains("SETOR UM", props);
    }

    [Fact]
    public void Tipo_nao_mapeado_passa_inalterado()
    {
        var props = Capturar("{@Objeto}", new { Campo = "valor-qualquer" });
        Assert.Contains("valor-qualquer", props);
    }

    [Fact]
    public void Entidade_nula_nao_quebra_a_policy()
    {
        Lancamento? nulo = null;
        var props = Capturar("{@Lancamento}", nulo!);
        Assert.NotNull(props);
    }

    // Limite conhecido: destructuring só alcança o objeto passado como parâmetro. String
    // já interpolada não passa pela policy — este teste documenta que o vazamento é real
    // nesse caminho, para que a convenção de template com placeholder seja levada a sério.
    [Fact]
    public void String_interpolada_nao_e_protegida_pela_policy()
    {
        var nome = "PAULO DA SILVA";
        var props = Capturar("{Mensagem}", $"colaborador {nome}");
        Assert.Contains("PAULO DA SILVA", props);
    }

    // ----- helpers ---------------------------------------------------------

    /// Roda o template por um logger real com a policy e devolve o evento renderizado.
    private static string Capturar(string template, object valor)
    {
        var sink = new SinkDeMemoria();
        using var log = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Destructure.With<PiiDestructuringPolicy>()
            .WriteTo.Sink(sink)
            .CreateLogger();

        log.Information(template, valor);

        var evento = Assert.Single(sink.Eventos);
        return string.Join(" | ", evento.Properties.Select(p => p.Key + "=" + p.Value));
    }

    private sealed class SinkDeMemoria : ILogEventSink
    {
        public List<LogEvent> Eventos { get; } = new();
        public void Emit(LogEvent logEvent) => Eventos.Add(logEvent);
    }
}
