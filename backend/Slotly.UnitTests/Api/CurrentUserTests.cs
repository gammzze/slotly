using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Slotly.Api.Security;
using Slotly.Application.Common;
using Slotly.Application.Exceptions;
using Slotly.Application.Security;

namespace Slotly.UnitTests.Api;

public class CurrentUserTests
{
    private static CurrentUser For(ClaimsPrincipal principal) =>
        new(new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal } });

    [Fact]
    public void Reads_user_and_tenant_from_claims()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        var user = For(TestPrincipals.User(Roles.Owner, tenantId, userId));

        Assert.True(user.IsAuthenticated);
        Assert.Equal(userId, user.UserId);
        Assert.Equal(tenantId, user.TenantId);
        Assert.True(user.IsInRole(Roles.Owner));
        Assert.False(user.IsInRole(Roles.Customer));
    }

    [Fact]
    public void Customer_has_no_tenant()
    {
        var user = For(TestPrincipals.User(Roles.Customer));

        Assert.Null(user.TenantId);
        Assert.Throws<ForbiddenException>(() => user.RequireTenantId());
    }

    [Fact]
    public void Anonymous_user_has_no_identity()
    {
        var user = For(TestPrincipals.Anonymous());

        Assert.False(user.IsAuthenticated);
        Assert.Null(user.UserId);
        Assert.Throws<UnauthorizedException>(() => user.RequireUserId());
    }

    [Fact]
    public void Malformed_tenant_claim_is_ignored()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", Guid.NewGuid().ToString()), new Claim(SlotlyClaimTypes.TenantId, "not-a-guid")],
            "Test"));

        Assert.Null(For(principal).TenantId);
    }

    [Fact]
    public void No_http_context_means_anonymous()
    {
        var user = new CurrentUser(new HttpContextAccessor());

        Assert.False(user.IsAuthenticated);
        Assert.Null(user.TenantId);
    }
}
