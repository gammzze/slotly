using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Slotly.Application.Auth;
using Slotly.Application.Auth.Dtos;
using Slotly.Application.Exceptions;
using Slotly.Application.Security;
using Slotly.Domain.Entities;
using Slotly.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Slotly.Infrastructure.Identity;

public class AuthService : IAuthService
{
    private const string InvalidCredentialsMessage = "E-posta veya parola hatalı.";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITokenService _tokens;
    private readonly IValidator<RegisterRequest> _registerValidator;
    private readonly IValidator<LoginRequest> _loginValidator;
    private readonly IValidator<RegisterBusinessRequest> _registerBusinessValidator;
    private readonly AppDbContext _db;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        ITokenService tokens,
        IValidator<RegisterRequest> registerValidator,
        IValidator<LoginRequest> loginValidator,
        IValidator<RegisterBusinessRequest> registerBusinessValidator,
        AppDbContext db)
    {
        _userManager = userManager;
        _tokens = tokens;
        _registerValidator = registerValidator;
        _loginValidator = loginValidator;
        _registerBusinessValidator = registerBusinessValidator;
        _db = db;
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

    public async Task<AuthResponse> RegisterBusinessAsync(
        RegisterBusinessRequest request, CancellationToken ct = default)
    {
        await ValidateAsync(_registerBusinessValidator, request, ct);

        var email = request.Email.Trim();
        var slug = request.Slug.Trim().ToLowerInvariant();
        var fullName = request.FullName.Trim();

        if (await _userManager.FindByEmailAsync(email) is not null)
        {
            throw new ConflictException("Bu e-posta ile zaten bir hesap var.");
        }

        if (await _db.Tenants.AnyAsync(t => t.Slug == slug, ct))
        {
            throw new ConflictException("Bu sayfa adresi (slug) başka bir işletme tarafından kullanılıyor.");
        }

        // UserManager aynı AppDbContext'i kullandığı için Identity işlemleri de bu transaction'a dahil.
        // Herhangi bir adım hata verirse using bloğu commit edilmemiş transaction'ı geri alır.
        await using var transaction = await _db.Database.BeginTransactionAsync(ct);

        var tenant = new Tenant(request.BusinessName, slug, request.Category);
        _db.Tenants.Add(tenant);
        await _db.SaveChangesAsync(ct);

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = fullName,
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
            TenantId = tenant.Id
        };

        var created = await _userManager.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            throw new Application.Exceptions.ValidationException(ToErrors(created));
        }

        var roleResult = await _userManager.AddToRoleAsync(user, Roles.Owner);
        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException("Kullanıcıya Owner rolü atanamadı.");
        }

        // Tek kişilik işletmelerde sahibi aynı zamanda hizmet veren kişidir;
        // varsayılan çalışma saatleri bu çalışan kaydına bağlanır.
        var ownerStaff = new Staff(tenant.Id, fullName) { UserId = user.Id };
        _db.Staff.Add(ownerStaff);
        _db.WorkingHours.AddRange(DefaultWorkingHours(tenant.Id, ownerStaff.Id));
        await _db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);

        return await BuildResponseAsync(user, ct);
    }

    /// <summary>Pazartesi-Cumartesi 09:00-18:00, 12:30-13:30 mola. Pazar kapalı.</summary>
    public static IEnumerable<WorkingHour> DefaultWorkingHours(Guid tenantId, Guid staffId)
    {
        var days = new[]
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
            DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday
        };

        return days.Select(day => new WorkingHour(
            tenantId, staffId, day,
            new TimeOnly(9, 0), new TimeOnly(18, 0),
            new TimeOnly(12, 30), new TimeOnly(13, 30)));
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
