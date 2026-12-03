namespace Slotly.Application.Auth.Dtos;

public record CurrentUserDto(
    Guid Id,
    string Email,
    string FullName,
    Guid? TenantId,
    IReadOnlyList<string> Roles);
