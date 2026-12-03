using Slotly.Application.Security;

namespace Slotly.Application.Auth.Dtos;

public record AuthResponse(AuthTokens Tokens, CurrentUserDto User);
