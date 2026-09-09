using System.Collections.Generic;
using System.DirectoryServices.Protocols;
using System.Linq;
using System.Net;
using System.Runtime.Versioning;
using System.Security.Principal;
using Microsoft.Extensions.Configuration;

namespace He.App.Identity;

[SupportedOSPlatform("windows")]
public sealed class AdSearchService : IAdSearch
{
    private readonly IConfiguration _cfg;

    public AdSearchService(IConfiguration cfg)
    {
        _cfg = cfg;
        if (!cfg.GetValue("Auth:Ldap:UseSsl", false))
            throw new InvalidOperationException(
                "Auth:Ldap:UseSsl precisa ser true — busca LDAP sem TLS é proibida (fail-closed).");
    }

    public async Task<List<AdCandidato>> BuscarAsync(string q)
    {
        var termo = (q ?? "").Trim();
        if (termo.Length < 3) return new List<AdCandidato>(); // não consulta

        return await Task.Run(() =>
        {
            using var busca = NovaConexao(_cfg["Auth:Ldap:SearchUser"]!, _cfg["Auth:Ldap:SearchPassword"]!);
            busca.Bind();
            var baseDn = _cfg["Auth:Ldap:BaseDn"] ?? "";
            var esc = LdapLoginService.Escapa(termo);
            var req = new SearchRequest(baseDn,
                "(&(objectClass=user)(|(sAMAccountName=*" + esc + "*)(displayName=*" + esc + "*)))",
                SearchScope.Subtree, "sAMAccountName", "displayName", "objectSid")
            {
                SizeLimit = 25
            };
            var resp = (SearchResponse)busca.SendRequest(req);

            var lista = new List<AdCandidato>();
            foreach (SearchResultEntry e in resp.Entries)
            {
                var sam = Atributo(e, "sAMAccountName");
                if (sam is null) continue;
                var sid = Sid(e);
                var display = Atributo(e, "displayName");
                lista.Add(new AdCandidato(sid ?? "", sam, display ?? ""));
            }
            return lista;
        });
    }

    private LdapConnection NovaConexao(string usuario, string senha)
    {
        var server = _cfg["Auth:Ldap:Server"] ?? "";
        var (host, porta) = HostPorta(server);
        var conn = new LdapConnection(new LdapDirectoryIdentifier(host, porta));
        conn.SessionOptions.SecureSocketLayer = true;
        conn.Credential = new NetworkCredential(usuario, senha);
        conn.AuthType = AuthType.Basic;
        conn.Timeout = System.TimeSpan.FromSeconds(10);
        return conn;
    }

    private static (string host, int porta) HostPorta(string servidor)
    {
        if (string.IsNullOrWhiteSpace(servidor))
            throw new InvalidOperationException("Auth:Ldap:Server ausente.");
        var i = servidor.LastIndexOf(':');
        if (i > 0 && int.TryParse(servidor[(i + 1)..], out var p))
            return (servidor[..i], p);
        return (servidor, 636);
    }

    private static string? Atributo(SearchResultEntry e, string nome)
    {
        if (!e.Attributes.Contains(nome)) return null;
        var a = e.Attributes[nome];
        if (a is null || a.Count == 0 || a[0] is not string s) return null;
        return s;
    }

    private static string? Sid(SearchResultEntry e)
    {
        if (!e.Attributes.Contains("objectSid")) return null;
        var a = e.Attributes["objectSid"];
        if (a is null || a.Count == 0 || a[0] is not byte[] bytes) return null;
        return new SecurityIdentifier(bytes, 0).Value;
    }
}
