using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Slotly.Application.Auth;
using Slotly.Application.Auth.Dtos;
using Slotly.Application.Exceptions;
using Slotly.Application.Security;

namespace Slotly.Infrastructure.Identity;

public class AuthService : IAuthService
{
    private const string InvalidCredentialsMessage = "E-posta veya parola hatalı.";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITokenService _tokens;
    private readonly IValidator<RegisterRequest> _registerValidator;
    private readonly IValidator<LoginRequest> _loginValidator;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        ITokenService tokens,
        IValidator<RegisterRequest> registerValidator,
        IValidator<LoginRequest> loginValidator)
    {
        _userManager = userManager;
        _tokens = tokens;
        _registerValidator = registerValidator;
        _loginValidator = loginValidator;
    }

    public async Task<AuthResponse> RegisterCustomerAsync(RegisterRequest request, CancellationToken ct = default)
    {
        await ValidateAsync(_registerValidator, request, ct);

        var email = request.Email.Trim();

        if (await _userManager.FindByEmailAsync(email) is not null)
        {
            throw new ConflictException("Bu e-posta ile zaten bir hesap var.");
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = request.FullName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim()
        };

        var created = await _userManager.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            throw new Application.Exceptions.ValidationException(ToErrors(created));
        }

        var roleResult = await _userManager.AddToRoleAsync(user, Roles.Customer);
        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);
            throw new InvalidOperationException("Kullanıcıya rol atanamadı.");
        }

        return await BuildResponseAsync(user, ct);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        await ValidateAsync(_loginValidator, request, ct);

        var user = await _userManager.FindByEmailAsync(request.Email.Trim());

        if (user is null)
        {
            // Zamanlama koruması: kullanıcı yokken de bir parola özetleme maliyeti öde.
            _userManager.PasswordHasher.HashPassword(new ApplicationUser(), request.Password);
            throw new UnauthorizedException(InvalidCredentialsMessage);
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            throw new UnauthorizedException(InvalidCredentialsMessage);
        }

        if (!await _userManager.CheckPasswordAsync(user, request.Password))
        {
            await _userManager.AccessFailedAsync(user);
            throw new UnauthorizedException(InvalidCredentialsMessage);
        }

        await _userManager.ResetAccessFailedCountAsync(user);

        return await BuildResponseAsync(user, ct);
    }

    public async Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            throw new UnauthorizedException("Oturum geçersiz. Lütfen tekrar giriş yap.");
        }

        var tokens = await _tokens.RefreshAsync(request.RefreshToken, ct);
        var userId = ReadUserId(tokens.AccessToken);
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new UnauthorizedException("Oturum geçersiz. Lütfen tekrar giriş yap.");

        return new AuthResponse(tokens, await ToDtoAsync(user));
    }

    public async Task LogoutAsync(RefreshRequest request, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            await _tokens.RevokeAsync(request.RefreshToken, ct);
        }
    }

    public async Task<CurrentUserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("Kullanıcı", userId);

        return await ToDtoAsync(user);
    }

    private async Task<AuthResponse> BuildResponseAsync(ApplicationUser user, CancellationToken ct)
    {
        var dto = await ToDtoAsync(user);
        var tokenUser = new TokenUser(dto.Id, dto.Email, dto.FullName, dto.TenantId, dto.Roles);
        var tokens = await _tokens.CreateAsync(tokenUser, ct);

        return new AuthResponse(tokens, dto);
    }

    private async Task<CurrentUserDto> ToDtoAsync(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        return new CurrentUserDto(user.Id, user.Email!, user.FullName, user.TenantId, roles.ToList());
    }

    private static Guid ReadUserId(string accessToken)
    {
        var jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(accessToken);
        return Guid.Parse(jwt.Subject);
    }

    private static async Task ValidateAsync<T>(IValidator<T> validator, T request, CancellationToken ct)
    {
        var result = await validator.ValidateAsync(request, ct);
        if (result.IsValid)
        {
            return;
        }

        var errors = result.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

        throw new Application.Exceptions.ValidationException(errors);
    }

    private static Dictionary<string, string[]> ToErrors(IdentityResult result) =>
        result.Errors
            .GroupBy(e => e.Code)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());
}
