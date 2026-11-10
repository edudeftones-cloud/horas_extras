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
    public string? MotivoBloqueio { get; set; }           // aborto por conteúdo (não estrutura): mensagem ao operador
}

public sealed class Competencia
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public DateOnly PeriodoInicio { get; set; }
    public DateOnly PeriodoFim { get; set; }
    public DateTime ImportadaEm { get; set; }
    public bool Ativa { get; set; }
    public string UsuarioImportacao { get; set; } = "";
}

public sealed class Secao
{
    public int Id { get; set; }
    public int CompetenciaId { get; set; }
    public string Descricao { get; set; } = "";
    public string NormDescricao { get; set; } = "";
    public string Supervisor { get; set; } = "";
    public string Gerencia { get; set; } = "";
    public string Diretoria { get; set; } = "";
    public string NormSupervisor { get; set; } = "";
    public string NormGerencia { get; set; } = "";
    public string NormDiretoria { get; set; } = "";
}

public sealed class Lancamento
{
    public int Id { get; set; }
    public int CompetenciaId { get; set; }
    public int SecaoId { get; set; }
    public string Chapa { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Funcao { get; set; } = "";
    public DateOnly Data { get; set; }
    public int Minutos { get; set; }
}

public sealed class Vinculo
{
    public int Id { get; set; }
    public string ObjectSid { get; set; } = "";
    public string SamAccountName { get; set; } = "";
    public string DisplayNameAD { get; set; } = "";
    public string NormNome { get; set; } = "";
    public DateTime VinculadoEm { get; set; }
    public string VinculadoPor { get; set; } = "";
}

public sealed class EventoAcesso
{
    public int Id { get; set; }
    public DateTime Utc { get; set; }
    public string SamAccountName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Tipo { get; set; } = "";
    public int? CompetenciaId { get; set; }
    public string Pagina { get; set; } = "";
    public string Recorte { get; set; } = "";
}

public sealed class AuditoriaAdmin
{
    public int Id { get; set; }
    public DateTime Utc { get; set; }
    public string SamAccountName { get; set; } = "";
    public string Acao { get; set; } = "";
    public string Detalhe { get; set; } = "";
}

public enum DivergenciaTipo
{
    ExtraAcima2h = 0,
    Intrajornada = 1,
    Dias7SemFolga = 2,
    Interjornada = 3,
    BatidasIncluidas = 4
}
