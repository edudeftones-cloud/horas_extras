namespace He.App.Domain;

public sealed class CompetenciaDados
{
    public string Nome { get; set; } = "";                 // ex.: "Setembro/2026"
    public DateOnly PeriodoInicio { get; set; }
    public DateOnly PeriodoFim { get; set; }
    public List<SecaoDados> Secoes { get; set; } = new();
    public List<LancamentoDados> Lancamentos { get; set; } = new();
}

public sealed class SecaoDados
{
    public string Descricao { get; set; } = "";
    public string Supervisor { get; set; } = "";
    public string Gerencia { get; set; } = "";
    public string Diretoria { get; set; } = "";
    public string NormDescricao => Texto.Norm(Descricao);
    public string NormSupervisor => Texto.Norm(Supervisor);
    public string NormGerencia => Texto.Norm(Gerencia);
    public string NormDiretoria => Texto.Norm(Diretoria);
}

public sealed class LancamentoDados
{
    public string Chapa { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Funcao { get; set; } = "";
    public string Secao { get; set; } = "";
    public DateOnly Data { get; set; }
    public int Minutos { get; set; }
}

public sealed class ImportResult
{
    public CompetenciaDados Dados { get; set; } = new();
    public List<string> Erros { get; set; } = new();      // erros em linhas/abas (não abortam)
    public List<string> Avisos { get; set; } = new();     // siglas casadas, fallback, quase-iguais
    public bool Abortar { get; set; }                     // erro estrutural (aba/cabeçalho ausente)
}
