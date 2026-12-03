namespace Slotly.Application.Security;

/// <summary>W3-T6: Controller'larda [Authorize(Policy = Policies.X)] ile kullanılır.</summary>
public static class Policies
{
    /// <summary>Bir işletmeye bağlı (tenant_id claim'i olan) işletme sahibi.</summary>
    public const string OwnerOnly = nameof(OwnerOnly);

    /// <summary>Bir işletmeye bağlı sahip veya çalışan.</summary>
    public const string StaffOrOwner = nameof(StaffOrOwner);

    /// <summary>Müşteri hesabı.</summary>
    public const string CustomerOnly = nameof(CustomerOnly);

    /// <summary>Platform yöneticisi.</summary>
    public const string PlatformAdminOnly = nameof(PlatformAdminOnly);
}
