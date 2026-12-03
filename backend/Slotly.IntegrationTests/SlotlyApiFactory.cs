using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Slotly.Application.Auth.Dtos;
using Testcontainers.MsSql;

namespace Slotly.IntegrationTests;

/// <summary>
/// Gerçek API'yi bellekte, Docker'da açılan geçici bir SQL Server'a karşı çalıştırır.
/// Ortam "Testing": migration + seed çalışır, geliştiricinin user secrets'ı yüklenmez.
/// </summary>
public class SlotlyApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string DemoPassword = "Demo1234!";
    public const string OwnerEmail = "owner@ayse-guzellik.local";
    public const string CustomerEmail = "customer@slotly.local";
    public const string AdminEmail = "admin@slotly.local";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _sql.GetConnectionString());
        builder.UseSetting("Jwt:SigningKey", "integration-test-signing-key-0123456789-abcdef");
        builder.UseSetting("Seed:DemoPassword", DemoPassword);
        // Testler peş peşe login olur; rate limit testi WithWebHostBuilder ile 5'e indirir.
        builder.UseSetting("RateLimiting:Login:PermitLimit", "1000");
    }

    public Task InitializeAsync() => _sql.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _sql.DisposeAsync();
    }

    public async Task<AuthResponse> LoginAsync(string email, string password = DemoPassword)
    {
        var response = await CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
    }

    public HttpClient CreateClient(string accessToken)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<SlotlyApiFactory>
{
    public const string Name = "api";
}
