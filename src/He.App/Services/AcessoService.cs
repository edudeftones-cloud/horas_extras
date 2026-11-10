using He.App.Data;
using He.App.Domain;
using Microsoft.EntityFrameworkCore;

namespace He.App.Services;

/// Ponto único de cálculo do escopo de um gestor (mapa mensal + titular + acesso manual).
/// Usado por /api/me, /api/dados, /api/divergencias e /api/admin/evolucao.
public sealed class AcessoService(HeStore store, AcessoStore acessos, TimeProvider relogio, IConfiguration cfg)
{
    public DateOnly Hoje() => FusoHospital.Hoje(relogio.GetUtcNow(), cfg["App:FusoHorario"]);

    /// Escopo da pessoa sobre as seções de uma competência (null = sem competência: só
    /// titular e acesso manual contam, o mapa mensal fica vazio).
    public async Task<EscopoPessoa> EscopoAsync(string pessoaNorm, int? competenciaId)
    {
        var secoes = competenciaId is null
            ? new List<SecaoDados>()
            : (await store.SecoesDa(competenciaId.Value).AsNoTracking().ToListAsync()).Select(SecaoDadosDe).ToList();
        return EscopoService.Calcular(secoes, pessoaNorm, await acessos.FontesAsync(), Hoje());
    }

    public static SecaoDados SecaoDadosDe(Secao s) => new()
    {
        Descricao = s.Descricao,
        Supervisor = s.Supervisor,
        Gerencia = s.Gerencia,
        Diretoria = s.Diretoria,
    };
}
