using Slotly.Application.Auth.Dtos;

namespace Slotly.Application.Auth;

public interface IAuthService
{
    Task<AuthResponse> RegisterCustomerAsync(RegisterRequest request, CancellationToken ct = default);

    /// <summary>Owner kullanıcı + Tenant + varsayılan çalışma saatleri; tek transaction.</summary>
    Task<AuthResponse> RegisterBusinessAsync(RegisterBusinessRequest request, CancellationToken ct = default);

    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);

    Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken ct = default);

    Task LogoutAsync(RefreshRequest request, CancellationToken ct = default);

    Task<CurrentUserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct = default);
}
