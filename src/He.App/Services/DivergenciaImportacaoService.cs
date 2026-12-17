using He.App.Data;
using He.App.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace He.App.Services;

public sealed class DivergenciaImportacaoResultadoDto
{
    public bool Sucesso { get; set; }
    public int DivergenciaCompetenciaId { get; set; }
    public string Competencia { get; set; } = "";
    public int Lancamentos { get; set; }
    public int Colaboradores { get; set; }
    public List<string> Erros { get; set; } = new();
    public List<string> Avisos { get; set; } = new();
    public string? Erro { get; set; }
}

public sealed class DivergenciaImportacaoService(HeStore store, ILogger<DivergenciaImportacaoService> logger)
{
    /// Resultado para divergências não gravadas porque os extras do mesmo envio foram recusados.
    public static DivergenciaImportacaoResultadoDto RecusadaPorExtras() => new()
    {
        Erro = "Divergências não importadas: a planilha de extras do mesmo envio foi recusada.",
    };

    /// `inicio`/`fim` são o período da competência ativa: a divergência só entra se o período
    /// da planilha sobrepõe o dela, senão grava dias que não pertencem a essa competência.
    public async Task<DivergenciaImportacaoResultadoDto> ImportarAsync(Stream arquivo, int competenciaId,
        DateOnly inicio, DateOnly fim, string usuario)
    {
        var res = new DivergenciaImportacaoResultadoDto();

        DivergenciaImportResult importado;
        try
        {
            importado = DivergenciaImportador.Importar(arquivo, logger);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Divergência: falha ao parsear planilha para competência {CompetenciaId}", competenciaId);
            res.Erro = "Arquivo inválido ou corrompido.";
            return res;
        }

        res.Erros = importado.Erros;
        res.Avisos = importado.Avisos;
        if (importado.Abortar)
        {
            res.Erro = "Estrutura da planilha inválida.";
            return res;
        }

        if (ErroDePeriodo(importado.Dados, inicio, fim) is { } erroPeriodo)
        {
            res.Erro = erroPeriodo;
            return res;
        }

        await PreencherCadeiaDoMapaAsync(importado.Dados.Lancamentos, competenciaId);

        try
        {
            res.DivergenciaCompetenciaId = await store.SubstituirDivergenciaAsync(importado.Dados, competenciaId, usuario);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Divergência: falha ao gravar competência {CompetenciaId}", competenciaId);
            res.Erro = "Não foi possível gravar a competência de divergências.";
            return res;
        }

        res.Competencia = importado.Dados.Nome;
        res.Lancamentos = importado.Dados.Lancamentos.Count;
        res.Colaboradores = importado.Dados.Lancamentos
            .Select(l => l.Chapa).Where(c => c.Length > 0).Distinct(StringComparer.Ordinal).Count();
        res.Sucesso = true;
        return res;
    }

    internal static string? ErroDePeriodo(DivergenciaDados dados, DateOnly inicio, DateOnly fim)
    {
        var sobrepoe = dados.PeriodoInicio <= fim && dados.PeriodoFim >= inicio;
        if (sobrepoe) return null;

        return $"Período da divergência ({dados.PeriodoInicio:dd/MM/yyyy} a {dados.PeriodoFim:dd/MM/yyyy}) " +
            $"não coincide com a competência ativa ({inicio:dd/MM/yyyy} a {fim:dd/MM/yyyy}). " +
            "Importe uma planilha de divergências do mesmo período da competência ativa.";
    }

    // Resolver supervisão/gerência a partir do mapa de seções da competência
    private async Task PreencherCadeiaDoMapaAsync(List<DivergenciaLancamentoDados> lancamentos, int competenciaId)
    {
        var secoes = await store.SecoesDa(competenciaId).ToListAsync();
        if (secoes.Count == 0) return;

        var mapa = secoes.ToDictionary(s => s.NormDescricao, s => s, StringComparer.Ordinal);
        foreach (var l in lancamentos)
        {
            if (l.Supervisao.Length > 0 && l.Gerencia.Length > 0) continue;
            var normSec = Texto.Norm(l.Secao);
            if (normSec.Length > 0 && mapa.TryGetValue(normSec, out var sec))
            {
                if (l.Supervisao.Length == 0) l.Supervisao = sec.Supervisor;
                if (l.Gerencia.Length == 0) l.Gerencia = sec.Gerencia;
            }
        }
    }
}
