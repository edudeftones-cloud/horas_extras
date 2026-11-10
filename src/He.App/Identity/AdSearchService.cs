using System.Collections.Generic;
using System.DirectoryServices.Protocols;
using System.Linq;
using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace He.App.Identity;

public sealed class AdSearchService : IAdSearch, IContaBuscaVerificador
{
    private readonly IConfiguration _cfg;
    private readonly ILogger<AdSearchService> _log;

    public AdSearchService(IConfiguration cfg, ILogger<AdSearchService> log)
    {
        _cfg = cfg;
        _log = log;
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

    // Só testa o bind da conta de busca. Código 49 (invalidCredentials) = senha rejeitada;
    // demais falhas (rede, DC, TLS) = indisponível. Nunca loga a senha nem o DN.
    public async Task<ContaBuscaStatus> VerificarAsync(CancellationToken ct)
    {
        var usuario = _cfg["Auth:Ldap:SearchUser"];
        var senha = _cfg["Auth:Ldap:SearchPassword"];
        // Sem bind com credencial vazia: bind simples com senha vazia é bind anônimo, que o AD
        // costuma aceitar, e isso daria Ok falso com a senha de busca de fato ausente.
        if (string.IsNullOrWhiteSpace(usuario) || string.IsNullOrWhiteSpace(senha))
            return ContaBuscaStatus.CredencialRejeitada;

        return await Task.Run(() =>
        {
            try
            {
                using var busca = NovaConexao(usuario, senha);
                busca.Bind();
                return ContaBuscaStatus.Ok;
            }
            catch (LdapException ex) when (ex.ErrorCode == 49)
            {
                return ContaBuscaStatus.CredencialRejeitada;
            }
            catch (Exception ex)
            {
                _log.LogWarning("Verificação da conta de busca falhou: {Tipo} (codigo {Codigo})",
                    ex.GetType().Name, (ex as LdapException)?.ErrorCode);
                return ContaBuscaStatus.Indisponivel;
            }
        }, ct);
    }

    // Pessoa + usuário + conta habilitada (bit 2 de userAccountControl desligado).
    private const string FiltroAtivos =
        "(&(objectCategory=person)(objectClass=user)(!(userAccountControl:1.2.840.113556.1.4.803:=2))(sAMAccountName={0}*))";
    private const string Alfabeto = "abcdefghijklmnopqrstuvwxyz0123456789";
    private const int ProfundidadeMax = 6;
    // MaxPageSize padrão do AD. No Linux a libldap devolve as primeiras N entradas SEM lançar
    // exceção quando o limite estoura (medido: fatia "0*" = 1000 de >1000), então o corte é
    // detectado também pelo ResultCode e pela contagem.
    private const int LimiteServidor = 1000;

    // Sem controle de paginação: no Linux a libldap devolve "feature is not supported" com
    // PageResultRequestControl contra o AD. Fatiamos pela inicial do sAMAccountName e, se uma
    // fatia estoura o limite do servidor (MaxPageSize), subdividimos (a* → aa*, ab*, ...).
    public async Task<List<AdCandidato>> ListarUsuariosAtivosAsync()
    {
        return await Task.Run(() =>
        {
            using var busca = NovaConexao(_cfg["Auth:Ldap:SearchUser"]!, _cfg["Auth:Ldap:SearchPassword"]!);
            busca.Bind();
            var baseDn = _cfg["Auth:Ldap:BaseDn"] ?? "";
            var porSid = new Dictionary<string, AdCandidato>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in Alfabeto + "._-")
                Fatia(busca, baseDn, c.ToString(), porSid);
            return porSid.Values.ToList();
        });
    }

    private static void Fatia(LdapConnection conn, string baseDn, string prefixo, Dictionary<string, AdCandidato> porSid,
        bool exato = false)
    {
        // exato: o login é igual ao prefixo (sem '*'), que nenhuma subfatia "prefixo+c*" cobre.
        var filtro = string.Format(FiltroAtivos, LdapLoginService.Escapa(prefixo));
        if (exato) filtro = filtro.Replace("*))", "))");
        var req = new SearchRequest(baseDn, filtro, SearchScope.Subtree, "sAMAccountName", "displayName", "objectSid");
        SearchResponse? resp;
        bool cortada;
        try
        {
            resp = (SearchResponse)conn.SendRequest(req);
            cortada = resp.ResultCode == ResultCode.SizeLimitExceeded || resp.Entries.Count >= LimiteServidor;
        }
        catch (DirectoryOperationException ex) when (ex.Response?.ResultCode == ResultCode.SizeLimitExceeded)
        {
            resp = null;
            cortada = true;
        }
        if (cortada)
        {
            if (prefixo.Length >= ProfundidadeMax)
                throw new InvalidOperationException($"Fatia LDAP '{prefixo}*' ainda excede {LimiteServidor} contas.");
            Fatia(conn, baseDn, prefixo, porSid, exato: true);
            foreach (var c in Alfabeto + "._-")
                Fatia(conn, baseDn, prefixo + c, porSid);
            return;
        }
        foreach (SearchResultEntry e in resp!.Entries)
        {
            var sam = Atributo(e, "sAMAccountName");
            var display = Atributo(e, "displayName");
            var sid = Sid(e);
            if (sam is null || string.IsNullOrEmpty(display) || sid is null) continue;
            porSid[sid] = new AdCandidato(sid, sam, display);
        }
    }

    private LdapConnection NovaConexao(string usuario, string senha)
    {
        var server = _cfg["Auth:Ldap:Server"] ?? "";
        var (host, porta) = HostPorta(server);
        var conn = new LdapConnection(new LdapDirectoryIdentifier(host, porta));
        conn.SessionOptions.SecureSocketLayer = true;
        conn.SessionOptions.ReferralChasing = ReferralChasingOptions.None;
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
        if (a is null || a.Count == 0) return null;
        return LdapLoginService.Valor(a[0]);
    }

    private static string? Sid(SearchResultEntry e)
    {
        if (!e.Attributes.Contains("objectSid")) return null;
        var a = e.Attributes["objectSid"];
        if (a is null || a.Count == 0 || a[0] is not byte[] bytes) return null;
        return SidConverter.SddlDeSid(bytes);
    }
}
