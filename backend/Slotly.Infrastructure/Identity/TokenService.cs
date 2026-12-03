using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Slotly.Application.Exceptions;
using Slotly.Application.Security;
using Slotly.Infrastructure.Persistence;

namespace Slotly.Infrastructure.Identity;

public class TokenService : ITokenService
{
    private const string InvalidTokenMessage = "Oturum geçersiz. Lütfen tekrar giriş yap.";

    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly JwtOptions _options;
    private readonly TimeProvider _time;

    public TokenService(
        AppDbContext db,
        UserManager<ApplicationUser> userManager,
        IOptions<JwtOptions> options,
        TimeProvider time)
    {
        _db = db;
        _userManager = userManager;
        _options = options.Value;
        _time = time;
    }

    public async Task<AuthTokens> CreateAsync(TokenUser user, CancellationToken ct = default)
    {
        var now = _time.GetUtcNow();
        var (accessToken, accessExpires) = BuildAccessToken(user, now);
        var (rawRefresh, refreshEntity) = BuildRefreshToken(user.Id, now);

        _db.RefreshTokens.Add(refreshEntity);
        await _db.SaveChangesAsync(ct);

        return new AuthTokens(accessToken, accessExpires, rawRefresh, refreshEntity.ExpiresAt);
    }

    public async Task<AuthTokens> RefreshAsync(string refreshToken, CancellationToken ct = default)
    {
        var now = _time.GetUtcNow();
        var hash = Hash(refreshToken);

        var stored = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct)
            ?? throw new UnauthorizedException(InvalidTokenMessage);

        if (stored.IsRevoked)
        {
            // Reuse detection: iptal edilmiş token tekrar kullanıldı, çalınma şüphesi.
            await RevokeAllForUserAsync(stored.UserId, now, ct);
            throw new UnauthorizedException(InvalidTokenMessage);
        }

        if (stored.IsExpired(now))
        {
            throw new UnauthorizedException(InvalidTokenMessage);
        }

        var user = await _userManager.FindByIdAsync(stored.UserId.ToString())
            ?? throw new UnauthorizedException(InvalidTokenMessage);

        if (await _userManager.IsLockedOutAsync(user))
        {
            throw new UnauthorizedException(InvalidTokenMessage);
        }

        var roles = await _userManager.GetRolesAsync(user);
        var tokenUser = new TokenUser(user.Id, user.Email!, user.FullName, user.TenantId, roles.ToList());

        var (accessToken, accessExpires) = BuildAccessToken(tokenUser, now);
        var (rawRefresh, newEntity) = BuildRefreshToken(user.Id, now);

        stored.Revoke(now, newEntity.Id);
        _db.RefreshTokens.Add(newEntity);
        await _db.SaveChangesAsync(ct);

        return new AuthTokens(accessToken, accessExpires, rawRefresh, newEntity.ExpiresAt);
    }

    public async Task RevokeAsync(string refreshToken, CancellationToken ct = default)
    {
        var hash = Hash(refreshToken);
        var stored = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (stored is null || stored.IsRevoked)
        {
            return;
        }

        stored.Revoke(_time.GetUtcNow());
        await _db.SaveChangesAsync(ct);
    }

    private async Task RevokeAllForUserAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        var active = await _db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ToListAsync(ct);

        foreach (var token in active)
        {
            token.Revoke(now);
        }

        await _db.SaveChangesAsync(ct);
    }

    private (string Token, DateTimeOffset ExpiresAt) BuildAccessToken(TokenUser user, DateTimeOffset now)
    {
        var expires = now.AddMinutes(_options.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new("name", user.FullName)
        };

        if (user.TenantId.HasValue)
        {
            claims.Add(new Claim(SlotlyClaimTypes.TenantId, user.TenantId.Value.ToString()));
        }

        claims.AddRange(user.Roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var jwt = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expires.UtcDateTime,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(jwt), expires);
    }

    private (string Raw, RefreshToken Entity) BuildRefreshToken(Guid userId, DateTimeOffset now)
    {
        var bytes = RandomNumberGenerator.GetBytes(64);
        var raw = Base64UrlEncoder.Encode(bytes);
        var entity = new RefreshToken(userId, Hash(raw), now.AddDays(_options.RefreshTokenDays), now);

        return (raw, entity);
    }

    private static string Hash(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToBase64String(bytes);
    }
}
