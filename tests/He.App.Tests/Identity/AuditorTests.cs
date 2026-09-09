using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using He.App.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Xunit;

public class AuditorTests
{
    private static async Task<bool> Autoriza(bool? ldapOk, string[] cfgUsers, string sam)
    {
        var claims = new List<Claim> { new(ClaimTypes.Name, sam) };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        var ctx = new AuthorizationHandlerContext(new[] { new AuditorRequisito() }, principal, null);
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["Auth:Auditores:Users:0"] = cfgUsers.Length > 0 ? cfgUsers[0] : ""
        }).Build();
        var reval = new FakeReval(ldapOk);
        await new AuditorAuthorizationHandler(reval, cfg, new MemoryCache(new MemoryCacheOptions())).HandleAsync(ctx);
        return ctx.HasSucceeded;
    }

    private sealed class FakeReval(bool? ok) : IAuditoriaRevalidador
    {
        public Task<bool> EhAuditorAsync(string sam) => Task.FromResult(ok ?? false);
    }

    [Fact]
    public async Task Membro_do_grupo_passa() => Assert.True(await Autoriza(true, [], "edu"));

    [Fact]
    public async Task Falha_ldap_nega() => Assert.False(await Autoriza(false, [], "edu"));

    [Fact]
    public async Task Config_bootstrap_passa() => Assert.True(await Autoriza(false, ["edu"], "edu"));

    [Fact]
    public async Task Nada_concede_nega() => Assert.False(await Autoriza(false, [], "edu"));
}
