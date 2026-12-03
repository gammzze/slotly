namespace Slotly.Application.Security;

public record TokenUser(
    Guid Id,
    string Email,
    string FullName,
    Guid? TenantId,
    IReadOnlyList<string> Roles);
