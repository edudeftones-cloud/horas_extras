using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace He.App.Health;

/// Resposta enxuta dos endpoints de saúde: status geral + nome/status por check.
/// Descrições só em Development (evita expor detalhes internos em produção).
public static class HealthJson
{
    public static Task Write(HttpContext ctx, HealthReport report, bool incluirDetalhes)
    {
        ctx.Response.ContentType = "application/json; charset=utf-8";
        var payload = new
        {
            status = report.Status.ToString(),
            duracaoMs = Math.Round(report.TotalDuration.TotalMilliseconds, 1),
            checks = report.Entries.Select(e => new
            {
                nome = e.Key,
                status = e.Value.Status.ToString(),
                descricao = incluirDetalhes ? e.Value.Description : null,
            }),
        };
        return ctx.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonOpts));
    }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };
}
