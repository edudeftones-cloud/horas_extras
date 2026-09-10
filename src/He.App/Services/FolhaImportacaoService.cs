using He.App.Data;
using He.App.Domain;

namespace He.App.Services;

public sealed class FolhaImportacaoResultadoDto
{
    public bool Sucesso { get; set; }
    public int FolhaCompetenciaId { get; set; }
    public string Competencia { get; set; } = "";
    public int Lancamentos { get; set; }
    public int Colaboradores { get; set; }
    public decimal Horas { get; set; }
    public decimal Valor { get; set; }
    public List<string> Erros { get; set; } = new();
    public List<string> Avisos { get; set; } = new();
    public string? Erro { get; set; }
}

/// Importa o extrato de folha (por competência) e grava via HeStore (transação única).
public sealed class FolhaImportacaoService(HeStore store)
{
    public async Task<FolhaImportacaoResultadoDto> ImportarAsync(Stream arquivo, string? competencia, string usuario)
    {
        var res = new FolhaImportacaoResultadoDto();

        FolhaImportResult importado;
        try
        {
            importado = FolhaImportador.Importar(arquivo, competencia);
        }
        catch
        {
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

        try
        {
            res.FolhaCompetenciaId = await store.SubstituirFolhaAsync(importado.Dados, usuario);
        }
        catch
        {
            res.Erro = "Não foi possível gravar a competência da folha (dados inconsistentes).";
            return res;
        }

        res.Competencia = importado.Dados.Nome;
        res.Lancamentos = importado.Dados.Lancamentos.Count;
        res.Colaboradores = importado.Dados.Lancamentos
            .Select(l => l.Chapa).Where(c => c.Length > 0).Distinct(StringComparer.Ordinal).Count();
        res.Horas = importado.Dados.Lancamentos.Sum(l => l.Horas);
        res.Valor = importado.Dados.Lancamentos.Sum(l => l.Valor);
        res.Sucesso = true;
        return res;
    }
}
