namespace Slotly.Application.Common;

/// <summary>
/// İsteği yapan kullanıcının JWT'den okunan bilgileri.
/// Application katmanı HttpContext'i bilmez; bu arayüz üzerinden okur.
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    Guid? UserId { get; }
    Guid? TenantId { get; }
    bool IsInRole(string role);
}
