using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace He.App.Identity;

public sealed record AuditorRequisito : IAuthorizationRequirement;

public sealed class AuditorAuthorizationHandler(
    IAuditoriaRevalidador reval, IConfiguration cfg, IMemoryCache cache)
    : AuthorizationHandler<AuditorRequisito>
{
    private static readonly System.TimeSpan Ttl = System.TimeSpan.FromMinutes(5);

    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext ctx, AuditorRequisito req)
    {
        var sam = ctx.User.FindFirst(ClaimTypes.Name)?.Value
                  ?? ctx.User.Identity?.Name ?? "";

        // fail-closed com cache curto (TTL 5 min)
        var ehAuditor = await cache.GetOrCreateAsync($"aud:{sam}", async e =>
        {
            e.AbsoluteExpirationRelativeToNow = Ttl;
            return await reval.EhAuditorAsync(sam);
        });

        var users = cfg.GetSection("Auth:Auditores:Users").Get<string[]>()
                    ?? System.Array.Empty<string>();
        if (ehAuditor == true || users.Contains(sam, System.StringComparer.OrdinalIgnoreCase))
            ctx.Succeed(req);
    }
}
