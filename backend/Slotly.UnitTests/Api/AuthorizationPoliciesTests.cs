using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Slotly.Api.Security;
using Slotly.Application.Security;

namespace Slotly.UnitTests.Api;

public class AuthorizationPoliciesTests
{
    private static readonly IAuthorizationService Authorization = new ServiceCollection()
        .AddLogging()
        .AddAuthorization(AuthorizationPolicies.Configure)
        .BuildServiceProvider()
        .GetRequiredService<IAuthorizationService>();

    private static async Task<bool> Allowed(ClaimsPrincipal user, string policy) =>
        (await Authorization.AuthorizeAsync(user, policy)).Succeeded;

    [Theory]
    [InlineData(Roles.Owner)]
    [InlineData(Roles.Staff)]
    public async Task StaffOrOwner_allows_business_roles_with_tenant(string role)
    {
        Assert.True(await Allowed(TestPrincipals.User(role, Guid.NewGuid()), Policies.StaffOrOwner));
    }

    [Theory]
    [InlineData(Roles.Customer)]
    [InlineData(Roles.PlatformAdmin)]
    public async Task StaffOrOwner_rejects_other_roles(string role)
    {
        Assert.False(await Allowed(TestPrincipals.User(role, Guid.NewGuid()), Policies.StaffOrOwner));
    }

    [Fact]
    public async Task StaffOrOwner_rejects_owner_without_tenant_claim()
    {
        Assert.False(await Allowed(TestPrincipals.User(Roles.Owner), Policies.StaffOrOwner));
    }

    [Fact]
    public async Task Policies_reject_anonymous()
    {
        foreach (var policy in new[]
                 { Policies.OwnerOnly, Policies.StaffOrOwner, Policies.CustomerOnly, Policies.PlatformAdminOnly })
        {
            Assert.False(await Allowed(TestPrincipals.Anonymous(), policy));
        }
    }

    [Fact]
    public async Task OwnerOnly_allows_owner_with_tenant()
    {
        Assert.True(await Allowed(TestPrincipals.User(Roles.Owner, Guid.NewGuid()), Policies.OwnerOnly));
    }

    [Theory]
    [InlineData(Roles.Staff)]
    [InlineData(Roles.Customer)]
    public async Task OwnerOnly_rejects_non_owners(string role)
    {
        Assert.False(await Allowed(TestPrincipals.User(role, Guid.NewGuid()), Policies.OwnerOnly));
    }

    [Fact]
    public async Task CustomerOnly_allows_only_customer()
    {
        Assert.True(await Allowed(TestPrincipals.User(Roles.Customer), Policies.CustomerOnly));
        Assert.False(await Allowed(TestPrincipals.User(Roles.Owner, Guid.NewGuid()), Policies.CustomerOnly));
    }

    [Fact]
    public async Task PlatformAdminOnly_allows_only_admin()
    {
        Assert.True(await Allowed(TestPrincipals.User(Roles.PlatformAdmin), Policies.PlatformAdminOnly));
        Assert.False(await Allowed(TestPrincipals.User(Roles.Owner, Guid.NewGuid()), Policies.PlatformAdminOnly));
    }
}
