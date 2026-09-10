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
        // AD devolve referrals (ForestDnsZones/DomainDnsZones/Configuration); não seguir
        // (senão o SearchRequest lança DirectoryOperationException em ambiente Linux).
        conn.SessionOptions.ReferralChasing = ReferralChasingOptions.None;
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
        if (a is null || a.Count == 0) return null;
        return Valor(a[0]);
    }

    // O AD pode devolver atributos de texto como byte[] — em UTF-8 ou no code page
    // legado (Latin-1/Windows-1252). Tenta UTF-8 estrito; se inválido, interpreta Latin-1.
    internal static string? Valor(object? v) => v switch
    {
        string s => s,
        byte[] b => Decodificar(b),
        _ => null,
    };

    private static string Decodificar(byte[] b)
    {
        try
        {
            return new System.Text.UTF8Encoding(false, true).GetString(b);
        }
        catch (System.Text.DecoderFallbackException)
        {
            var chars = new char[b.Length];
            for (var i = 0; i < b.Length; i++) chars[i] = (char)b[i];
            return new string(chars);
        }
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
        foreach (var v in e.Attributes["memberOf"])
        {
            var s = Valor(v);
            if (!string.IsNullOrEmpty(s)) res.Add(s);
        }
        return res;
    }
}
