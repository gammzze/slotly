namespace Slotly.Application.Auth.Dtos;

public record RegisterRequest(string FullName, string Email, string Password, string? PhoneNumber);
