using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotly.Application.Auth.Dtos;
using Slotly.Application.Security;
using Slotly.Infrastructure.Identity;
using Slotly.Infrastructure.Persistence;

namespace Slotly.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuthFlowTests
{
    private readonly SlotlyApiFactory _factory;

    public AuthFlowTests(SlotlyApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<(RegisterRequest Request, AuthResponse Response)> RegisterCustomerAsync()
    {
        var request = new RegisterRequest(
            "Test Müşteri", $"customer-{Guid.NewGuid():N}@example.com", SlotlyApiFactory.DemoPassword, null);
        var response = await _factory.CreateClient().PostAsJsonAsync("/api/auth/register", request);
        response.EnsureSuccessStatusCode();
        return (request, (await response.Content.ReadFromJsonAsync<AuthResponse>(SlotlyApiFactory.Json))!);
    }

    private Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        _factory.CreateClient().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(refreshToken));

    // ---- W3-T4: register-business ----

    [Fact]
    public async Task Register_business_creates_owner_tenant_staff_and_working_hours()
    {
        var request = RegisterBusinessHelper.NewRequest();

        var auth = await RegisterBusinessHelper.RegisterAsync(_factory, request);

        Assert.Contains(Roles.Owner, auth.User.Roles);
        Assert.NotNull(auth.User.TenantId);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tenant = await db.Tenants.SingleAsync(t => t.Slug == request.Slug);
        Assert.Equal(auth.User.TenantId, tenant.Id);

        var staff = await db.Staff.SingleAsync(s => s.TenantId == tenant.Id);
        Assert.Equal(auth.User.Id, staff.UserId);
        Assert.Equal(6, await db.WorkingHours.CountAsync(w => w.StaffId == staff.Id));

        // Yeni işletmenin token'ı hemen kendi paneline erişebilir.
        var services = await _factory.CreateClient(auth.Tokens.AccessToken).GetAsync("/api/services");
        Assert.Equal(HttpStatusCode.OK, services.StatusCode);
    }

    [Fact]
    public async Task Register_business_with_taken_slug_returns_409()
    {
        var request = RegisterBusinessHelper.NewRequest() with { Slug = "ayse-guzellik" };

        var response = await _factory.CreateClient()
            .PostAsJsonAsync("/api/auth/register-business", request, SlotlyApiFactory.Json);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Register_business_rolls_back_tenant_when_user_creation_fails()
    {
        // Doğrulayıcıdan geçen ama Identity'nin reddettiği (boşluklu) kullanıcı adı:
        // Tenant kaydı transaction içinde yazıldıktan sonra hata oluşur.
        var request = RegisterBusinessHelper.NewRequest() with { Email = $"bad user {Guid.NewGuid():N}@example.com" };

        var response = await _factory.CreateClient()
            .PostAsJsonAsync("/api/auth/register-business", request, SlotlyApiFactory.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        // Hatanın doğrulayıcıdan değil, transaction içindeki Identity adımından geldiğini doğrula.
        Assert.Contains("InvalidUserName", await response.Content.ReadAsStringAsync());

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Tenants.AnyAsync(t => t.Slug == request.Slug));
    }

    [Fact]
    public async Task Register_business_rejects_invalid_slug()
    {
        var request = RegisterBusinessHelper.NewRequest() with { Slug = "Ayşe Güzellik!" };

        var response = await _factory.CreateClient()
            .PostAsJsonAsync("/api/auth/register-business", request, SlotlyApiFactory.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- W3-T8: parola kuralları ----

    [Theory]
    [InlineData("kisa1A")]
    [InlineData("tamamikucuk1")]
    [InlineData("TAMAMIBUYUK1")]
    [InlineData("RakamYokParola")]
    public async Task Weak_password_is_rejected(string password)
    {
        var request = new RegisterRequest("Zayıf Parola", $"weak-{Guid.NewGuid():N}@example.com", password, null);

        var response = await _factory.CreateClient().PostAsJsonAsync("/api/auth/register", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- W3-T5 / DoD: rotation + reuse detection ----

    [Fact]
    public async Task Refresh_rotates_token()
    {
        var (_, auth) = await RegisterCustomerAsync();

        var response = await RefreshAsync(auth.Tokens.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rotated = await response.Content.ReadFromJsonAsync<AuthResponse>(SlotlyApiFactory.Json);
        Assert.NotEqual(auth.Tokens.RefreshToken, rotated!.Tokens.RefreshToken);
    }

    [Fact]
    public async Task Reusing_old_refresh_token_revokes_the_whole_session()
    {
        var (_, auth) = await RegisterCustomerAsync();
        var rotated = await (await RefreshAsync(auth.Tokens.RefreshToken))
            .Content.ReadFromJsonAsync<AuthResponse>(SlotlyApiFactory.Json);

        var reuse = await RefreshAsync(auth.Tokens.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);

        // Çalıntı şüphesi: meşru görünen yeni token da artık geçersiz.
        var afterReuse = await RefreshAsync(rotated!.Tokens.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_refresh_token()
    {
        var (_, auth) = await RegisterCustomerAsync();

        var logout = await _factory.CreateClient()
            .PostAsJsonAsync("/api/auth/logout", new RefreshRequest(auth.Tokens.RefreshToken));
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(auth.Tokens.RefreshToken)).StatusCode);
    }

    // ---- DoD: DB'de düz parola veya düz refresh token yok ----

    [Fact]
    public async Task Database_stores_only_hashes()
    {
        var (request, auth) = await RegisterCustomerAsync();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = await userManager.FindByIdAsync(auth.User.Id.ToString());
        Assert.NotNull(user!.PasswordHash);
        Assert.DoesNotContain(request.Password, user.PasswordHash);

        var tokens = await db.RefreshTokens.Where(t => t.UserId == auth.User.Id).ToListAsync();
        Assert.NotEmpty(tokens);
        Assert.All(tokens, t => Assert.NotEqual(auth.Tokens.RefreshToken, t.TokenHash));
        Assert.False(await db.RefreshTokens.AnyAsync(t => t.TokenHash == auth.Tokens.RefreshToken));
    }

    // ---- W3-T7: lockout + rate limit ----

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        var (request, _) = await RegisterCustomerAsync();
        var client = _factory.CreateClient();

        for (var i = 0; i < 5; i++)
        {
            var wrong = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(request.Email, "Yanlis1234"));
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        }

        // Doğru parola bile 15 dk boyunca reddedilir.
        var correct = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(request.Email, request.Password));
        Assert.Equal(HttpStatusCode.Unauthorized, correct.StatusCode);
    }

    [Fact]
    public async Task Sixth_login_attempt_within_a_minute_is_rate_limited()
    {
        using var limited = _factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:Login:PermitLimit", "5"));
        var client = limited.CreateClient();
        var login = new LoginRequest("nobody@example.com", "Yanlis1234");

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", login)).StatusCode);
        }

        var sixth = await client.PostAsJsonAsync("/api/auth/login", login);
        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
        Assert.True(sixth.Headers.Contains("Retry-After"));
    }

    // ---- W3-T8: CORS ----

    [Theory]
    [InlineData("http://localhost:3000", true)]
    [InlineData("https://evil.example.com", false)]
    public async Task Cors_allows_only_frontend_origin(string origin, bool allowed)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/auth/login");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");

        var response = await _factory.CreateClient().SendAsync(request);

        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Me_returns_current_user()
    {
        var owner = await _factory.LoginAsync(SlotlyApiFactory.OwnerEmail);

        var me = await _factory.CreateClient(owner.Tokens.AccessToken)
            .GetFromJsonAsync<CurrentUserDto>("/api/auth/me", SlotlyApiFactory.Json);

        Assert.Equal(SlotlyApiFactory.OwnerEmail, me!.Email);
        Assert.Contains(Roles.Owner, me.Roles);
    }
}
