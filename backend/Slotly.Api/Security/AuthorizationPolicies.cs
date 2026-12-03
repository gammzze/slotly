using Microsoft.AspNetCore.Authorization;
using Slotly.Application.Security;

namespace Slotly.Api.Security;

public static class AuthorizationPolicies
{
    public static void Configure(AuthorizationOptions options)
    {
        // İşletme rolleri tenant_id claim'i olmadan anlamsız: bir işletmeye bağlı olmak zorunlu.
        options.AddPolicy(Policies.OwnerOnly, policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(Roles.Owner)
            .RequireClaim(SlotlyClaimTypes.TenantId));

        options.AddPolicy(Policies.StaffOrOwner, policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(Roles.Owner, Roles.Staff)
            .RequireClaim(SlotlyClaimTypes.TenantId));

        options.AddPolicy(Policies.CustomerOnly, policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(Roles.Customer));

        options.AddPolicy(Policies.PlatformAdminOnly, policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(Roles.PlatformAdmin));
    }
}
