using System.Collections.Generic;

namespace He.App.Identity;

public sealed record AdCandidato(string Sid, string Sam, string DisplayName);

public interface IAdSearch
{
    Task<List<AdCandidato>> BuscarAsync(string q);

    /// Todas as contas de pessoa habilitadas (paginado no servidor). Base da sugestão de
    /// vínculo em lote: o casamento por nome é feito localmente, sem acento/caixa — filtro
    /// LDAP por substring é sensível a acento ("Gonçalves" ≠ "GONCALVES").
    Task<List<AdCandidato>> ListarUsuariosAtivosAsync();
}
