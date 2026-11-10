using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using He.App.Identity;

namespace He.App.Tests.Fakes;

/// Fake de busca no AD: devolve <see cref="Resultados"/> pré-configurados e registra a
/// última consulta; <c>Falhar</c> simula indisponibilidade da infraestrutura LDAP (→ 503).
public sealed class FakeAdSearch : IAdSearch
{
    public List<AdCandidato> Resultados { get; } = new();
    public string? UltimaQuery { get; private set; }
    public bool Falhar { get; set; }

    public Task<List<AdCandidato>> BuscarAsync(string q)
    {
        UltimaQuery = q;
        if (Falhar)
            throw new TimeoutException("DC indisponível (simulado).");
        return Task.FromResult(Resultados);
    }

    public List<AdCandidato> Usuarios { get; } = new();

    public Task<List<AdCandidato>> ListarUsuariosAtivosAsync()
    {
        if (Falhar)
            throw new TimeoutException("DC indisponível (simulado).");
        return Task.FromResult(Usuarios);
    }
}
