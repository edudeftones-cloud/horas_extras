namespace He.App.Domain;

// DTOs do import da folha (extrato por competência).
public sealed class FolhaDados
{
    public string Nome { get; set; } = "";   // MM/AAAA
    public int Ano { get; set; }
    public int Mes { get; set; }
    public List<FolhaLancamentoDados> Lancamentos { get; set; } = new();
}

public sealed class FolhaLancamentoDados
{
    public string Chapa { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Funcao { get; set; } = "";
    public string Secao { get; set; } = "";
    public string Supervisor { get; set; } = "";
    public string Gerencia { get; set; } = "";
    public string Diretoria { get; set; } = "";
    public string Evento { get; set; } = "";   // HE60 | HE100 | DSR | DIF | OUTRO
    public decimal Horas { get; set; }
    public decimal Valor { get; set; }
}

public sealed class FolhaImportResult
{
    public FolhaDados Dados { get; set; } = new();
    public List<string> Erros { get; set; } = new();
    public List<string> Avisos { get; set; } = new();
    public bool Abortar { get; set; }
}

// Entidades EF.
public sealed class FolhaCompetencia
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";     // "03/2026"
    public int Ano { get; set; }
    public int Mes { get; set; }
    public DateTime ImportadaEm { get; set; }
    public string UsuarioImportacao { get; set; } = "";
}

public sealed class FolhaLancamento
{
    public int Id { get; set; }
    public int FolhaCompetenciaId { get; set; }
    public string Chapa { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Funcao { get; set; } = "";
    public string Secao { get; set; } = "";
    public string NormSecao { get; set; } = "";
    public string Supervisor { get; set; } = "";
    public string NormSupervisor { get; set; } = "";
    public string Gerencia { get; set; } = "";
    public string NormGerencia { get; set; } = "";
    public string Diretoria { get; set; } = "";
    public string NormDiretoria { get; set; } = "";
    public string Evento { get; set; } = "";
    public decimal Horas { get; set; }
    public decimal Valor { get; set; }
}
