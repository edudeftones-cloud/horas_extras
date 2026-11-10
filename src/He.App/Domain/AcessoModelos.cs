namespace He.App.Domain;

// Catálogo de seções do RH (aba "BASE SEÇÃO" da BASE_GESTOR). Substituído a cada importação.
public sealed class SecaoBase
{
    public int Id { get; set; }
    public string Codigo { get; set; } = "";          // ex.: 16.0.1.02.02.01.00
    public string Descricao { get; set; } = "";
    public string NormDescricao { get; set; } = "";
    public string Nivel { get; set; } = "";
}

// Titular de função de confiança (aba "TITULARES_CONFIANÇA"). Substituído a cada importação;
// Excluido = retirado pelo admin (vale até a próxima importação) ou desligado na planilha.
public sealed class Titular
{
    public int Id { get; set; }
    public string Chapa { get; set; } = "";
    public string Nome { get; set; } = "";
    public string NormNome { get; set; } = "";
    public string CodigoSecao { get; set; } = "";
    public string DescricaoSecao { get; set; } = "";
    public string Funcao { get; set; } = "";
    public string Situacao { get; set; } = "";
    public bool Excluido { get; set; }
}

// Titular retirado à mão pelo admin. Sobrevive à reimportação da BASE (que substitui a tabela
// Titulares). ChaveChapa = Texto.ChaveChapa da chapa; sem chapa vale "" e a casa é pelo NormNome.
public sealed class TitularExcluidoManual
{
    public int Id { get; set; }
    public string ChaveChapa { get; set; } = "";
    public string NormNome { get; set; } = "";
    public DateTime ExcluidoEm { get; set; }
    public string Por { get; set; } = "";

    public static TitularExcluidoManual DeTitular(Titular t, DateTime em, string por) => new()
    {
        ChaveChapa = Texto.ChaveChapa(t.Chapa), NormNome = t.NormNome, ExcluidoEm = em, Por = por
    };

    public bool Corresponde(Titular t)
    {
        var chave = Texto.ChaveChapa(t.Chapa);
        return chave.Length > 0
            ? ChaveChapa == chave
            : ChaveChapa.Length == 0 && NormNome == t.NormNome;
    }
}

// Acesso concedido manualmente pelo admin (substituto de férias, encarregado pontual).
// Secoes = descrições separadas por '|'. ValidoAte é inclusiva, no fuso do hospital.
public sealed class AcessoManual
{
    public const char Separador = '|';

    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public string NormNome { get; set; } = "";
    public string Secoes { get; set; } = "";
    public bool IncluiSubordinadas { get; set; }
    public string Motivo { get; set; } = "";
    public DateOnly? ValidoAte { get; set; }
    public DateTime CriadoEm { get; set; }
    public string CriadoPor { get; set; } = "";

    public IEnumerable<string> ListaSecoes()
        => Secoes.Split(Separador, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public bool Vigente(DateOnly hoje) => ValidoAte is null || hoje <= ValidoAte.Value;
}

public sealed class BaseGestorImportacao
{
    public int Id { get; set; }
    public DateTime ImportadaEm { get; set; }
    public string Usuario { get; set; } = "";
    public string Arquivo { get; set; } = "";
    public int Secoes { get; set; }
    public int Titulares { get; set; }
}

public sealed class BaseGestorDados
{
    public List<SecaoBase> Secoes { get; set; } = new();
    public List<Titular> Titulares { get; set; } = new();
}

public sealed class BaseGestorImportResult
{
    public BaseGestorDados Dados { get; set; } = new();
    public List<string> Erros { get; set; } = new();
    public List<string> Avisos { get; set; } = new();
    public bool Abortar { get; set; }
}

public sealed record FontesEscopo(
    IReadOnlyList<SecaoBase> SecoesBase,
    IReadOnlyList<Titular> Titulares,
    IReadOnlyList<AcessoManual> Acessos)
{
    public static readonly FontesEscopo Vazia = new(
        Array.Empty<SecaoBase>(), Array.Empty<Titular>(), Array.Empty<AcessoManual>());
}
