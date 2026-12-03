using Slotly.Application.Exceptions;

namespace Slotly.Application.Common;

public static class CurrentUserExtensions
{
    public static Guid RequireUserId(this ICurrentUser user) =>
        user.UserId ?? throw new UnauthorizedException("Oturum geçersiz. Lütfen tekrar giriş yap.");

    public static Guid RequireTenantId(this ICurrentUser user) =>
        user.TenantId ?? throw new ForbiddenException("Bu işlem için bir işletmeye bağlı olman gerekiyor.");
}
