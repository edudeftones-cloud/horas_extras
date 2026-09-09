using System.Collections.Generic;

namespace He.App.Identity;

public sealed record AdCandidato(string Sid, string Sam, string DisplayName);

public interface IAdSearch
{
    Task<List<AdCandidato>> BuscarAsync(string q);
}
