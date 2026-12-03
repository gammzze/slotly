using System.Net.Http.Json;
using Slotly.Application.Auth.Dtos;
using Slotly.Domain.Enums;

namespace Slotly.IntegrationTests;

internal static class RegisterBusinessHelper
{
    public static RegisterBusinessRequest NewRequest()
    {
        var unique = Guid.NewGuid().ToString("N")[..10];
        return new RegisterBusinessRequest(
            FullName: "Test Sahibi",
            Email: $"owner-{unique}@example.com",
            Password: SlotlyApiFactory.DemoPassword,
            PhoneNumber: null,
            BusinessName: "Test Berber",
            Slug: $"test-berber-{unique}",
            Category: BusinessCategory.Barber);
    }

    public static async Task<AuthResponse> RegisterAsync(SlotlyApiFactory factory, RegisterBusinessRequest? request = null)
    {
        var response = await factory.CreateClient()
            .PostAsJsonAsync("/api/auth/register-business", request ?? NewRequest(), SlotlyApiFactory.Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(SlotlyApiFactory.Json))!;
    }
}
