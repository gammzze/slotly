namespace Slotly.Application.Security;

public interface ITokenService
{
    Task<AuthTokens> CreateAsync(TokenUser user, CancellationToken ct = default);

    Task<AuthTokens> RefreshAsync(string refreshToken, CancellationToken ct = default);

    Task RevokeAsync(string refreshToken, CancellationToken ct = default);
}
