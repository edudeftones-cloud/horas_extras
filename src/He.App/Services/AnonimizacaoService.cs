using System.Security.Cryptography;
using System.Text;
using He.App.Data;
using He.App.Domain;
using Microsoft.EntityFrameworkCore;

namespace He.App.Services;

public sealed class AnonimizacaoResultado
{
    public string Pseudonimo { get; set; } = "";
    public List<string> Chapas { get; set; } = new();
    public int Lancamentos { get; set; }
    public int Folha { get; set; }
    public int Divergencias { get; set; }
    public int Eventos { get; set; }
    public int Vinculos { get; set; }
    public int Titulares { get; set; }
    public int AcessosManuais { get; set; }
    public int ExclusoesManuais { get; set; }

    public int Total => Lancamentos + Folha + Divergencias + Eventos + Vinculos + Titulares + AcessosManuais
        + ExclusoesManuais;
}

/// Anonimização de dado pessoal (LGPD, direito ao esquecimento).
///
/// Substitui os campos que identificam a pessoa por um pseudônimo estável e preserva os
/// agregados (minutos, horas, valor, datas) — sem isso o histórico de horas extras da seção
/// mudaria retroativamente e os relatórios já emitidos deixariam de fechar.
///
/// `AuditoriaAdmin` é preservada de propósito: trilha de operação administrativa tem base
/// legal própria (obrigação legal / exercício regular de direito) e é o que prova quem fez o
/// quê — inclusive a própria anonimização. `EventoAcesso`, que é log de navegação e não
/// trilha de obrigação legal, é pseudonimizado por inteiro.
///
/// LIMITE DECLARADO: a matrícula (chapa) é preservada, porque é a chave que mantém os
/// agregados por pessoa coerentes. Quem tem acesso à base de RH re-identifica por ela. O
/// resultado é portanto PSEUDONIMIZAÇÃO, não anonimização irreversível no sentido do art. 12
/// da LGPD. Ver docs/PRIVACY.md §5.
public sealed class AnonimizacaoService(AppDbContext db, ISalLgpd sal, ILogger<AnonimizacaoService> logger)
{
    /// Pseudônimo estável para a matrícula: mesma chapa → mesmo pseudônimo, então as linhas
    /// anonimizadas continuam agregáveis entre si. Não reversível sem o sal.
    ///
    /// 12 hex = 48 bits. Com 6 hex (24 bits) e ~10 mil colaboradores a expectativa era de
    /// umas 3 colisões — e como o pseudônimo vai para o campo Nome, colisão funde pessoas
    /// distintas em qualquer agregado por nome. 48 bits torna isso desprezível.
    public string PseudonimoDe(string chave)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(sal.Valor + "|" + chave.Trim()));
        return "ANON-" + Convert.ToHexString(bytes)[..12].ToLowerInvariant();
    }

    public async Task<AnonimizacaoResultado?> AnonimizarAsync(ResolucaoTitular titular, string? sam,
        string motivo, string usuario, CancellationToken ct = default)
    {
        if (!titular.Existe) return null;

        // Base do pseudônimo: a matrícula quando existe (identificador estável do
        // colaborador). Só cai no SAM quando o titular tem vínculo AD e nenhum lançamento.
        var chave = titular.Chapas.Count > 0 ? titular.Chapas[0] : sam ?? "";
        if (chave.Length == 0) return null;

        var pseudo = PseudonimoDe(chave);
        var res = new AnonimizacaoResultado { Pseudonimo = pseudo, Chapas = titular.Chapas };

        // Transação única cobrindo LEITURA e escrita: anonimização parcial deixa o registro
        // pior que o original (parte identificável, parte não, sem rastro de qual). Ler
        // dentro da transação também evita que uma reimportação entre leitura e escrita
        // reponha o nome real em linhas que não seriam mais visitadas.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var chapas = titular.Chapas;

            var lancs = chapas.Count == 0 ? new List<Lancamento>()
                : await db.Lancamentos.Where(l => chapas.Contains(l.Chapa)).ToListAsync(ct);
            var folha = chapas.Count == 0 ? new List<FolhaLancamento>()
                : await db.FolhaLancamentos.Where(l => chapas.Contains(l.Chapa)).ToListAsync(ct);
            var divs = chapas.Count == 0 ? new List<DivergenciaLancamento>()
                : await db.DivergenciaLancamentos.Where(l => chapas.Contains(l.Chapa)).ToListAsync(ct);

            // Capturado ANTES de sobrescrever Nome: depois disso os nomes reais já não existem
            // nas linhas e não há como casar o Recorte dos eventos de outros usuários.
            var nomesNorm = NomesNormalizadosDo(titular, lancs, folha, divs);

            foreach (var l in lancs)
            {
                l.Nome = pseudo;
                l.Funcao = "";
                res.Lancamentos++;
            }

            foreach (var l in folha)
            {
                l.Nome = pseudo;
                l.Funcao = "";
                res.Folha++;
            }

            foreach (var l in divs)
            {
                l.Nome = pseudo;
                l.Funcao = "";
                // Jornada individual inteira: horário contratual, marcações de ponto e horas
                // trabalhadas. As batidas são o dado mais sensível da tabela — limpar só
                // `Horario` e deixar Batida1..4 seria incoerente com a própria justificativa.
                l.Horario = "";
                l.Batida1 = null;
                l.Batida2 = null;
                l.Batida3 = null;
                l.Batida4 = null;
                l.HTrab = null;
                res.Divergencias++;
            }

            // EventoAcesso é log de navegação, não trilha de obrigação legal: pseudonimiza
            // por inteiro. O SAM do AD costuma ser "nome.sobrenome", então mantê-lo deixaria
            // a pessoa identificada justamente nos registros de uso do painel.
            var samsDoTitular = titular.Vinculos.Select(v => v.SamAccountName)
                .Concat(string.IsNullOrWhiteSpace(sam) ? Array.Empty<string>() : new[] { sam })
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            res.Eventos = await PseudonimizarEventosAsync(samsDoTitular, nomesNorm, pseudo, ct);

            // Vínculo é o que liga a conta AD à pessoa na planilha: some por inteiro.
            foreach (var v in titular.Vinculos)
            {
                db.Vinculos.Remove(v);
                res.Vinculos++;
            }

            // Base de gestores do RH e acessos temporários guardam nome (e chapa) da pessoa:
            // somem por inteiro. Uma reimportação da BASE_GESTOR que ainda a liste a traz de
            // volta — isso é dado novo vindo do RH, não falha da anonimização (PRIVACY.md §5).
            var normsDoTitular = titular.Vinculos.Select(v => v.NormNome).Where(n => n.Length > 0)
                .Distinct(StringComparer.Ordinal).ToList();
            var funcoes = await db.Titulares
                .Where(t => chapas.Contains(t.Chapa) || normsDoTitular.Contains(t.NormNome)).ToListAsync(ct);
            db.Titulares.RemoveRange(funcoes);
            res.Titulares = funcoes.Count;
            var acessos = normsDoTitular.Count == 0
                ? new List<AcessoManual>()
                : await db.AcessosManuais.Where(a => normsDoTitular.Contains(a.NormNome)).ToListAsync(ct);
            db.AcessosManuais.RemoveRange(acessos);
            res.AcessosManuais = acessos.Count;

            // Exclusão manual guarda nome normalizado e chapa: também é dado da pessoa.
            var chavesChapa = chapas.Select(Texto.ChaveChapa).Where(k => k.Length > 0).ToList();
            var exclusoes = await db.TitularesExcluidosManual
                .Where(m => chavesChapa.Contains(m.ChaveChapa) || normsDoTitular.Contains(m.NormNome)).ToListAsync(ct);
            db.TitularesExcluidosManual.RemoveRange(exclusoes);
            res.ExclusoesManuais = exclusoes.Count;

            // Trilha: pseudônimo + motivo + contagens. O nome original NÃO entra aqui —
            // seria desfazer a anonimização dentro da própria prova de que ela aconteceu.
            db.AuditoriaAdmin.Add(new AuditoriaAdmin
            {
                Utc = DateTime.UtcNow,
                SamAccountName = usuario,
                Acao = "lgpd-anonimizar",
                Detalhe = $"pseudonimo={pseudo}; motivo={motivo.Trim()}; "
                        + $"chapas={(chapas.Count > 0 ? string.Join('/', chapas) : "-")}; "
                        + $"lancamentos={res.Lancamentos}; folha={res.Folha}; "
                        + $"divergencias={res.Divergencias}; eventos={res.Eventos}; vinculos={res.Vinculos}; "
                        + $"titulares={res.Titulares}; acessos={res.AcessosManuais}; exclusoes={res.ExclusoesManuais}",
            });

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(ct);
            logger.LogError(ex, "Anonimização falhou para {Pseudonimo} (nenhuma alteração aplicada)", pseudo);
            throw;
        }

        logger.LogInformation(
            "Anonimização LGPD concluída: {Pseudonimo}, {Total} registros ({Lancamentos} extras, "
            + "{Folha} folha, {Divergencias} divergências, {Eventos} eventos, {Vinculos} vínculos)",
            pseudo, res.Total, res.Lancamentos, res.Folha, res.Divergencias, res.Eventos, res.Vinculos);

        return res;
    }

    /// Nomes normalizados do titular: os de todas as linhas de lançamento e os dos vínculos AD.
    private static HashSet<string> NomesNormalizadosDo(ResolucaoTitular titular,
        List<Lancamento> lancs, List<FolhaLancamento> folha, List<DivergenciaLancamento> divs)
        => lancs.Select(l => l.Nome)
            .Concat(folha.Select(l => l.Nome))
            .Concat(divs.Select(l => l.Nome))
            .Concat(titular.Vinculos.Select(v => v.NormNome))
            .Select(n => Texto.Norm(n))
            .Where(n => n.Length > 0)
            .ToHashSet(StringComparer.Ordinal);

    /// Eventos do próprio titular (por SAM) saem por inteiro. Além deles, o Recorte de
    /// eventos de QUALQUER usuário que seja o nome do titular também é pseudonimizado.
    /// Devolve a quantidade de eventos alterados.
    private async Task<int> PseudonimizarEventosAsync(List<string> sams, ISet<string> nomesNorm,
        string pseudo, CancellationToken ct)
    {
        var doTitular = sams.Count == 0
            ? new List<EventoAcesso>()
            : await db.EventosAcesso.Where(e => sams.Contains(e.SamAccountName)).ToListAsync(ct);
        foreach (var e in doTitular)
        {
            e.SamAccountName = pseudo;
            e.DisplayName = pseudo;
            if (nomesNorm.Contains(Texto.Norm(e.Recorte))) e.Recorte = pseudo;
        }

        // Texto.Norm não é traduzível para SQL: carrega só eventos com Recorte preenchido.
        var idsDoTitular = doTitular.Select(e => e.Id).ToHashSet();
        var comRecorte = await db.EventosAcesso.Where(e => e.Recorte != "").ToListAsync(ct);
        var outros = comRecorte
            .Where(e => !idsDoTitular.Contains(e.Id) && nomesNorm.Contains(Texto.Norm(e.Recorte)))
            .ToList();
        foreach (var e in outros) e.Recorte = pseudo;

        return doTitular.Count + outros.Count;
    }
}
