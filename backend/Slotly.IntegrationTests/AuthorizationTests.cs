using System.Net;
using System.Net.Http.Json;
using Slotly.Application.Services.Dtos;

namespace Slotly.IntegrationTests;

/// <summary>W3-T9: token yok → 401, yanlış rol → 403, doğru rol → 200.</summary>
[Collection(ApiCollection.Name)]
public class AuthorizationTests
{
    private readonly SlotlyApiFactory _factory;

    public AuthorizationTests(SlotlyApiFactory factory)
    {
        _factory = factory;
    }

    private static CreateServiceRequest NewService() => new("Test Hizmeti", null, 30, 0, 250m);

    [Fact]
    public async Task No_token_returns_401_problem_details()
    {
        var response = await _factory.CreateClient().GetAsync("/api/services");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Invalid_token_returns_401()
    {
        var response = await _factory.CreateClient("not-a-real-jwt").GetAsync("/api/services");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Customer_cannot_list_business_services()
    {
        var customer = await _factory.LoginAsync(SlotlyApiFactory.CustomerEmail);

        var response = await _factory.CreateClient(customer.Tokens.AccessToken).GetAsync("/api/services");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Customer_cannot_use_owner_admin_endpoint()
    {
        var customer = await _factory.LoginAsync(SlotlyApiFactory.CustomerEmail);

        var response = await _factory.CreateClient(customer.Tokens.AccessToken)
            .PostAsJsonAsync("/api/services", NewService());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Platform_admin_without_tenant_cannot_use_business_endpoints()
    {
        var admin = await _factory.LoginAsync(SlotlyApiFactory.AdminEmail);

        var response = await _factory.CreateClient(admin.Tokens.AccessToken).GetAsync("/api/services");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Owner_lists_own_tenant_services()
    {
        var owner = await _factory.LoginAsync(SlotlyApiFactory.OwnerEmail);

        var response = await _factory.CreateClient(owner.Tokens.AccessToken).GetAsync("/api/services");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var services = await response.Content.ReadFromJsonAsync<List<ServiceDto>>(SlotlyApiFactory.Json);
        Assert.NotEmpty(services!);
    }

    [Fact]
    public async Task Owner_creates_service_in_own_tenant()
    {
        var owner = await _factory.LoginAsync(SlotlyApiFactory.OwnerEmail);
        var client = _factory.CreateClient(owner.Tokens.AccessToken);

        var response = await client.PostAsJsonAsync("/api/services", NewService());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ServiceDto>(SlotlyApiFactory.Json);
        var fetched = await client.GetAsync($"/api/services/{created!.Id}");
        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
    }

    [Fact]
    public async Task Owner_cannot_see_another_tenants_service()
    {
        var owner = await _factory.LoginAsync(SlotlyApiFactory.OwnerEmail);
        var created = await (await _factory.CreateClient(owner.Tokens.AccessToken)
                .PostAsJsonAsync("/api/services", NewService()))
            .Content.ReadFromJsonAsync<ServiceDto>(SlotlyApiFactory.Json);

        var otherOwner = await RegisterBusinessHelper.RegisterAsync(_factory);
        var response = await _factory.CreateClient(otherOwner.Tokens.AccessToken)
            .GetAsync($"/api/services/{created!.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
