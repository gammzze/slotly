using Slotly.Domain.Enums;

namespace Slotly.Application.Auth.Dtos;

public record RegisterBusinessRequest(
    string FullName,
    string Email,
    string Password,
    string? PhoneNumber,
    string BusinessName,
    string Slug,
    BusinessCategory Category);
