using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Crm.IntegrationTests;

public sealed class ApiTests(CrmApiFactory factory) : IClassFixture<CrmApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private sealed record Token(string AccessToken, string RefreshToken);

    private sealed record Created(Guid Id);

    private sealed record Page<T>(List<T> Items, int TotalCount);

    private sealed record CompanyRow(Guid Id, string Name, string? Domain);

    private async Task<HttpClient> AuthenticatedClientAsync()
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { email = CrmApiFactory.AdminEmail, password = CrmApiFactory.AdminPassword });
        login.EnsureSuccessStatusCode();

        var token = await login.Content.ReadFromJsonAsync<Token>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        return client;
    }

    [Fact]
    public async Task Health_endpoints_respond()
    {
        var client = factory.CreateClient();
        (await client.GetAsync("/health/live")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/health/ready")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Api_requires_authentication()
    {
        var client = factory.CreateClient();
        (await client.GetAsync("/api/v1/companies")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Wrong_password_returns_401_problem()
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = CrmApiFactory.AdminEmail, password = "nope" });
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Company_lifecycle_create_list_get_duplicate_delete()
    {
        var client = await AuthenticatedClientAsync();
        var domain = $"acme-{Guid.NewGuid():N}.com";

        var create = await client.PostAsJsonAsync("/api/v1/companies", new { name = "Acme Corp", domain, tags = new[] { "VIP" } });
        create.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = (await create.Content.ReadFromJsonAsync<Created>(Json))!.Id;

        var duplicate = await client.PostAsJsonAsync("/api/v1/companies", new { name = "Acme again", domain });
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var list = await client.GetFromJsonAsync<Page<CompanyRow>>("/api/v1/companies?search=acme&pageSize=10", Json);
        list!.Items.ShouldContain(c => c.Id == id);

        (await client.GetAsync($"/api/v1/companies/{id}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await client.DeleteAsync($"/api/v1/companies/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetAsync($"/api/v1/companies/{id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Invalid_command_returns_validation_problem()
    {
        var client = await AuthenticatedClientAsync();
        var response = await client.PostAsJsonAsync("/api/v1/contacts", new { firstName = "", lastName = "", email = "not-an-email" });
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Deal_board_and_dashboard_are_served()
    {
        var client = await AuthenticatedClientAsync();

        var create = await client.PostAsJsonAsync("/api/v1/deals", new { title = "Pilot", amount = 5000, currency = "USD" });
        create.StatusCode.ShouldBe(HttpStatusCode.Created);

        (await client.GetAsync("/api/v1/deals/board")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/api/v1/dashboard")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/api/v1/search?term=pil")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
