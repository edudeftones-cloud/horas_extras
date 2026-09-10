using System.Collections.Generic;
using System.DirectoryServices.Protocols;
using System.Linq;
using System.Net;
using Microsoft.Extensions.Configuration;

namespace He.App.Identity;

public sealed class LdapLoginService : ILdapLogin, IAuditoriaRevalidador
{
    private readonly IConfiguration _cfg;

    public LdapLoginService(IConfiguration cfg)
    {
        _cfg = cfg;
        if (!cfg.GetValue("Auth:Ldap:UseSsl", false))
            throw new InvalidOperationException(
                "Auth:Ldap:UseSsl precisa ser true — LDAP sem TLS é proibido (fail-closed).");
    }

    // "CHS\edu" | "edu" | "edu@chs.local" → "edu"
    public static string SamDe(string usuario)
        => usuario.Split('\\').Last().Split('@').First().Trim();

    // memberOf devolve DNs (CN=Grupo,OU=...,DC=...): casa o CN exato.
    public static bool EhMembro(string memberOfDn, string grupo)
        => memberOfDn.Contains("CN=" + grupo + ",", StringComparison.OrdinalIgnoreCase)
           || memberOfDn.Equals("CN=" + grupo, StringComparison.OrdinalIgnoreCase);

    // RFC4515: escapa caracteres especiais de filtro LDAP (autoridade única).
    internal static string Esc(char c) => c switch
    {
        '(' => "\\28", ')' => "\\29", '*' => "\\2a", '\\' => "\\5c", '\0' => "\\00",
        _ => c.ToString()
    };

    internal static string Escapa(string s) => string.Concat(s.Select(Esc));

    public async Task<UsuarioAd?> AutenticarAsync(string usuario, string senha)
    {
        var sam = SamDe(usuario);
        if (sam.Length == 0) return null;

        var dominio = _cfg["Auth:Ldap:Domain"] ?? "";
        var upn = sam + "@" + dominio;

        // 1) bind com as credenciais do usuário (valida a senha) — via UPN.
        try
        {
            await Task.Run(() =>
            {
                using var valida = NovaConexao(upn, senha);
                valida.Bind();
            });
        }
        catch (LdapException ex) when (ex.ErrorCode == 49)
        {
            return null; // credencial inválida ou usuário inexistente — 401 genérico
        }

        // 2) conta de busca lê os atributos (só depois do bind OK).
        return await Task.Run(() =>
        {
            using var busca = NovaConexao(_cfg["Auth:Ldap:SearchUser"]!, _cfg["Auth:Ldap:SearchPassword"]!);
            busca.Bind();
            var e = BuscarPorSam(busca, sam);
            if (e is null) return (UsuarioAd?)null;

            var samAtributo = Atributo(e, "sAMAccountName");
            // O claim/uso vem do ATRIBUTO devolvido — nunca da string crua do formulário.
            if (samAtributo is null || !samAtributo.Equals(sam, StringComparison.OrdinalIgnoreCase))
                return (UsuarioAd?)null;

            var sid = Sid(e);
            var display = Atributo(e, "displayName");
            return new UsuarioAd
            {
                Sam = samAtributo,
                Sid = sid ?? "",
                DisplayName = string.IsNullOrEmpty(display) ? samAtributo : display,
                Grupos = Membros(e)
            };
        });
    }

    public async Task<bool> EhAuditorAsync(string sam)
    {
        try
        {
            return await Task.Run(() =>
            {
                using var busca = NovaConexao(_cfg["Auth:Ldap:SearchUser"]!, _cfg["Auth:Ldap:SearchPassword"]!);
                busca.Bind();
                var e = BuscarPorSam(busca, SamDe(sam));
                if (e is null) return false;

                var grupos = (_cfg.GetSection("Auth:Ldap:AuditoresGroups").Get<string[]>()
                              ?? System.Array.Empty<string>())
                    .Select(CnDoGrupo).Where(g => g.Length > 0).ToArray();
                if (grupos.Length == 0) return false;

                return Membros(e).Any(m => grupos.Any(g => EhMembro(m, g)));
            });
        }
        catch
        {
            return false; // fail-closed: falha/timeout nunca concede
        }
    }

    private LdapConnection NovaConexao(string usuario, string senha)
    {
        var server = _cfg["Auth:Ldap:Server"] ?? "";
        var (host, porta) = HostPorta(server);
        var conn = new LdapConnection(new LdapDirectoryIdentifier(host, porta));
        conn.SessionOptions.SecureSocketLayer = true;

        // CA própria (ex.: CA interna do AD). Validamos a cadeia contra ela via callback —
        // não dependemos de SSL_CERT_FILE (que o .NET nem sempre honra no Linux).
        var caPath = _cfg["Auth:Ldap:CaCertPath"];
        if (!string.IsNullOrWhiteSpace(caPath) && System.IO.File.Exists(caPath))
        {
            var caPem = System.IO.File.ReadAllText(caPath);
            // File mounts podem gravar "\n" literal; normaliza antes de parsear.
            caPem = caPem.Replace("\\r", "").Replace("\\n", "\n");
            var ca = System.Security.Cryptography.X509Certificates.X509Certificate2.CreateFromPem(caPem);
            conn.SessionOptions.VerifyServerCertificate = (_, cert) =>
            {
                using var chain = new System.Security.Cryptography.X509Certificates.X509Chain();
                chain.ChainPolicy.RevocationMode = System.Security.Cryptography.X509Certificates.X509RevocationMode.NoCheck;
                chain.ChainPolicy.TrustMode = System.Security.Cryptography.X509Certificates.X509ChainTrustMode.CustomRootTrust;
                chain.ChainPolicy.CustomTrustStore.Add(ca);
                return chain.Build(new System.Security.Cryptography.X509Certificates.X509Certificate2(cert));
            };
        }

        conn.Credential = new NetworkCredential(usuario, senha);
        conn.AuthType = AuthType.Basic;
        conn.Timeout = System.TimeSpan.FromSeconds(10);
        return conn;
    }

    private SearchResultEntry? BuscarPorSam(LdapConnection conn, string sam)
    {
        var baseDn = _cfg["Auth:Ldap:BaseDn"] ?? "";
        var req = new SearchRequest(baseDn, "(&(objectClass=user)(sAMAccountName=" + Escapa(sam) + "))",
            SearchScope.Subtree, "sAMAccountName", "objectSid", "displayName", "memberOf");
        var resp = (SearchResponse)conn.SendRequest(req);
        return resp.Entries.Cast<SearchResultEntry>().FirstOrDefault();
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

    // "CHS\Auditores_HE" | "CN=Auditores_HE,OU=...,DC=..." | "Auditores_HE" → CN
    internal static string CnDoGrupo(string config)
    {
        var nome = config;
        var b = nome.LastIndexOf('\\');
        if (b >= 0) nome = nome[(b + 1)..];
        if (nome.StartsWith("CN=", System.StringComparison.OrdinalIgnoreCase))
        {
            nome = nome[3..];
            var c = nome.IndexOf(',');
            if (c >= 0) nome = nome[..c];
        }
        return nome.Trim();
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
        return SidConverter.SddlDeSid(bytes);
    }

    private static List<string> Membros(SearchResultEntry e)
    {
        var res = new List<string>();
        if (!e.Attributes.Contains("memberOf")) return res;
        var a = e.Attributes["memberOf"];
        foreach (var v in a)
            if (v is string s && s.Length > 0) res.Add(s);
        return res;
    }
}
