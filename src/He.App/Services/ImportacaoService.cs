using He.App.Data;
using He.App.Domain;
using Microsoft.Extensions.Logging;

namespace He.App.Services;

public sealed class VinculoOrfaoDto
{
    public string NormNome { get; set; } = "";
    public string Sam { get; set; } = "";
    public string DisplayName { get; set; } = "";
}

public sealed class ImportacaoResultadoDto
{
    public bool Sucesso { get; set; }
    public int CompetenciaId { get; set; }
    public int Secoes { get; set; }
    public int Lancamentos { get; set; }
    public List<string> Erros { get; set; } = new();
    public List<string> Avisos { get; set; } = new();
    public List<VinculoOrfaoDto> Orfaos { get; set; } = new();
    public string? Erro { get; set; }
}

/// Orquestra importação de planilha + relink de vínculos por NormNome + órfãos.
/// O commit acontece num único `SaveChanges` (transação) do store.
public sealed class ImportacaoService(HeStore store, ILogger<ImportacaoService> logger)
{
    public async Task<ImportacaoResultadoDto> ImportarAsync(Stream arquivo, string nome,
        DateOnly inicio, DateOnly fim, string usuario)
    {
        var res = new ImportacaoResultadoDto();

        ImportResult importado;
        try
        {
            importado = PlanilhaImportador.Importar(arquivo, nome, inicio, fim, logger);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Importação falhou ao parsear planilha: {NomeCompetencia}", nome);
            res.Sucesso = false;
            res.Erro = "Arquivo inválido ou corrompido.";
            return res;
        }

        res.Erros = importado.Erros;
        res.Avisos = importado.Avisos;

        if (importado.Abortar)
        {
            res.Sucesso = false;
            res.Erro = importado.MotivoBloqueio ?? "Estrutura da planilha inválida.";
            return res;
        }

        // Pré-validação defensiva: a Task 4 garante seções consistentes, mas um lançamento
        // apontando para seção ausente quebraria a transação do store no meio; aqui vira
        // 400 sem commit parcial.
        var normasPresentes = importado.Dados.Secoes
            .Select(s => s.NormDescricao)
            .Where(n => n.Length > 0)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var l in importado.Dados.Lancamentos)
        {
            var normSecao = Texto.Norm(l.Secao);
            if (normSecao.Length > 0 && !normasPresentes.Contains(normSecao))
            {
                res.Sucesso = false;
                res.Erro = $"Lançamento de '{l.Nome}' (chapa {l.Chapa}) referencia seção ausente: '{l.Secao}'.";
                return res;
            }
        }

        try
        {
            await store.SubstituirCompetenciaAsync(importado.Dados, usuario);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Importação falhou ao gravar competência: {NomeCompetencia}", nome);
            res.Sucesso = false;
            res.Erro = "Não foi possível gravar a competência (dados inconsistentes).";
            return res;
        }

        // O import sempre ativa a competência gravada — o Id vem da ativa.
        var ativa = await store.AtivaAsync();
        res.CompetenciaId = ativa?.Id ?? 0;
        res.Secoes = importado.Dados.Secoes.Count;
        res.Lancamentos = importado.Dados.Lancamentos.Count;

        // Relink por NormNome é automático (o vínculo referencia o NormNome); aqui apenas
        // coletamos os órfãos — vínculos cujo NormNome não lidera na nova ativa. Mantidos.
        var normasAtivas = importado.Dados.Secoes
            .SelectMany(s => new[] { s.NormSupervisor, s.NormGerencia, s.NormDiretoria })
            .Where(n => n.Length > 0)
            .ToHashSet(StringComparer.Ordinal);
        var vinculos = await store.ListarVinculosAsync();
        res.Orfaos = vinculos
            .Where(v => v.NormNome.Length > 0 && !normasAtivas.Contains(v.NormNome))
            .Select(v => new VinculoOrfaoDto
            {
                NormNome = v.NormNome,
                Sam = v.SamAccountName,
                DisplayName = v.DisplayNameAD
            })
            .ToList();

        res.Sucesso = true;
        return res;
    }
}
