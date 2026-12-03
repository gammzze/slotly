using System.Security.Claims;
using Slotly.Application.Security;

namespace Slotly.UnitTests.Api;

internal static class TestPrincipals
{
    public static ClaimsPrincipal Anonymous() => new(new ClaimsIdentity());

    public static ClaimsPrincipal User(string? role, Guid? tenantId = null, Guid? userId = null)
    {
        var claims = new List<Claim> { new("sub", (userId ?? Guid.NewGuid()).ToString()) };
        if (role is not null)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }
        if (tenantId is not null)
        {
            claims.Add(new Claim(SlotlyClaimTypes.TenantId, tenantId.Value.ToString()));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "Test", "name", ClaimTypes.Role));
    }
}
