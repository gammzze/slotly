using Slotly.Domain.Enums;

namespace Slotly.Application.Security;

public static class Roles
{
    public const string Customer = nameof(UserRole.Customer);
    public const string Owner = nameof(UserRole.Owner);
    public const string Staff = nameof(UserRole.Staff);
    public const string PlatformAdmin = nameof(UserRole.PlatformAdmin);

    public static readonly string[] All = [Customer, Owner, Staff, PlatformAdmin];
}
