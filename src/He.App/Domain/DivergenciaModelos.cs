namespace He.App.Domain;

public sealed class DivergenciaLancamentoDados
{
    public string Chapa { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Secao { get; set; } = "";
    public string Funcao { get; set; } = "";
    public string Horario { get; set; } = "";
    public string Turno { get; set; } = "";
    public string Intervalo { get; set; } = "";
    public string Supervisao { get; set; } = "";
    public string Gerencia { get; set; } = "";
    public string DiaSemana { get; set; } = "";
    public DateOnly Data { get; set; }
    public string? Batida1 { get; set; }
    public string? Batida2 { get; set; }
    public string? Batida3 { get; set; }
    public string? Batida4 { get; set; }
    public string? HTrab { get; set; }
    public string? ExtraAcima2h { get; set; }
    public string? Intrajornada { get; set; }
    public string? Interjornada { get; set; }
    public string? Dias7SemFolga { get; set; }
    public int? BatidasIncluidas { get; set; }
}

public sealed class DivergenciaDados
{
    public string Nome { get; set; } = "";
    public DateOnly PeriodoInicio { get; set; }
    public DateOnly PeriodoFim { get; set; }
    public List<DivergenciaLancamentoDados> Lancamentos { get; set; } = new();
}

public sealed class DivergenciaImportResult
{
    public DivergenciaDados Dados { get; set; } = new();
    public List<string> Erros { get; set; } = new();
    public List<string> Avisos { get; set; } = new();
    public bool Abortar { get; set; }
}

public sealed class DivergenciaCompetencia
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public DateOnly PeriodoInicio { get; set; }
    public DateOnly PeriodoFim { get; set; }
    public DateTime ImportadaEm { get; set; }
    public string UsuarioImportacao { get; set; } = "";
    public int CompetenciaId { get; set; }
}

public sealed class DivergenciaLancamento
{
    public int Id { get; set; }
    public int DivergenciaCompetenciaId { get; set; }
    public string Chapa { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Secao { get; set; } = "";
    public string NormSecao { get; set; } = "";
    public string Funcao { get; set; } = "";
    public string Horario { get; set; } = "";
    public string Turno { get; set; } = "";
    public string Intervalo { get; set; } = "";
    public string Supervisao { get; set; } = "";
    public string NormSupervisao { get; set; } = "";
    public string Gerencia { get; set; } = "";
    public string NormGerencia { get; set; } = "";
    public string DiaSemana { get; set; } = "";
    public DateOnly Data { get; set; }
    public string? Batida1 { get; set; }
    public string? Batida2 { get; set; }
    public string? Batida3 { get; set; }
    public string? Batida4 { get; set; }
    public string? HTrab { get; set; }
    public string? ExtraAcima2h { get; set; }
    public string? Intrajornada { get; set; }
    public string? Interjornada { get; set; }
    public string? Dias7SemFolga { get; set; }
    public int? BatidasIncluidas { get; set; }
}
