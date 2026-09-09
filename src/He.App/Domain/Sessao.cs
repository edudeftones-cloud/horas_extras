using System;
using System.Collections.Generic;
using System.Linq;

namespace He.App.Domain;

public sealed class EventoLinha
{
    public DateTime Utc { get; set; }
    public string Sam { get; set; } = "";
    public string Tipo { get; set; } = "";     // open|heartbeat|tab|filter|view|tentativa
}

public sealed class SessaoResult
{
    public string Sam { get; set; } = "";
    public DateTime Inicio { get; set; }
    public DateTime Fim { get; set; }
    public double Minutos { get; set; }
    public int Eventos { get; set; }
    public bool TemHeartbeatOuInteracao { get; set; }  // heartbeat|tab|filter|view presente
}

public static class Sessao
{
    public const int GapMinutos = 20;
    public const double CapHoras = 4;
    private static readonly HashSet<string> Interacao =
        new() { "heartbeat", "tab", "filter", "view" };

    /// Ordena por Utc e agrupa em sessões (gap ≤ GapMinutos). Duração = fim−início com cap.
    public static List<SessaoResult> Montar(IEnumerable<EventoLinha> eventos)
    {
        var lista = eventos.OrderBy(e => e.Utc).ToList();
        var outL = new List<SessaoResult>();
        int i = 0;
        while (i < lista.Count)
        {
            var inicio = lista[i].Utc; var fim = inicio;
            var eventosNaSessao = 0; var temInteracao = false;
            while (i < lista.Count)
            {
                var e = lista[i];
                if (eventosNaSessao > 0 && (e.Utc - fim).TotalMinutes > GapMinutos) break;
                fim = e.Utc; eventosNaSessao++;
                if (Interacao.Contains(e.Tipo)) temInteracao = true;
                i++;
            }
            double minutos = Math.Min((fim - inicio).TotalMinutes, CapHoras * 60);
            outL.Add(new SessaoResult {
                Sam = lista[i - 1].Sam, Inicio = inicio, Fim = fim,
                Minutos = Math.Round(minutos, 1), Eventos = eventosNaSessao,
                TemHeartbeatOuInteracao = temInteracao
            });
        }
        return outL;
    }

    // "acessou": ≥1 sessão com heartbeat/interação. Toda sessão gerada pelo /api/dados
    // começa com "open" (evento de servidor); sessão sem open não é gerada, logo
    // Acessou = existe sessão com interação/heartbeat presente.
    public static bool Acessou(IEnumerable<SessaoResult> sessoes)
        => sessoes.Any(s => s.TemHeartbeatOuInteracao);
}
