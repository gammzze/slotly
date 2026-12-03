using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Slotly.Application.Common;
using Slotly.Application.Security;

namespace Slotly.Api.Security;

public class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;

    public CurrentUser(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    private ClaimsPrincipal? Principal => _accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId => ReadGuid(JwtRegisteredClaimNames.Sub);

    public Guid? TenantId => ReadGuid(SlotlyClaimTypes.TenantId);

    public bool IsInRole(string role) => Principal?.IsInRole(role) == true;

    private Guid? ReadGuid(string claimType)
    {
        if (!IsAuthenticated)
        {
            return null;
        }

        var value = Principal!.FindFirst(claimType)?.Value;
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
