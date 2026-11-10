using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Crm.IntegrationTests;

/// <summary>
/// Walks through the main business flows end-to-end against real SQL Server + Redis,
/// so every query/command is translated and executed by the real database at least once.
/// </summary>
public sealed class EndToEndScenarioTests(CrmApiFactory factory) : IClassFixture<CrmApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private async Task<HttpClient> ClientAsync()
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = CrmApiFactory.AdminEmail, password = CrmApiFactory.AdminPassword });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonObject>())!["accessToken"]!.GetValue<string>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<Guid> CreateAsync(HttpClient client, string url, object body)
    {
        var response = await client.PostAsJsonAsync(url, body, Json);
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, text);
        return JsonNode.Parse(text)!["id"]!.GetValue<Guid>();
    }

    private static async Task<JsonNode> GetAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, $"{url} → {text}");
        return JsonNode.Parse(text)!;
    }

    private static async Task OkAsync(Task<HttpResponseMessage> call)
    {
        var response = await call;
        var text = await response.Content.ReadAsStringAsync();
        response.IsSuccessStatusCode.ShouldBeTrue($"{(int)response.StatusCode}: {text}");
    }

    [Fact]
    public async Task Sales_flow_lead_to_won_deal()
    {
        var client = await ClientAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];

        var campaignId = await CreateAsync(client, "/api/v1/campaigns", new
        {
            name = $"Spring {suffix}", type = "Webinar", startDate = "2026-03-01", budget = 1000, expectedRevenue = 10000
        });

        var leadId = await CreateAsync(client, "/api/v1/leads", new
        {
            firstName = "Mona", lastName = $"Hassan{suffix}", email = $"mona.{suffix}@example.com", phone = "+20 100",
            companyName = $"Nile {suffix}", jobTitle = "CTO", source = "Referral", campaignId
        });

        (await GetAsync(client, $"/api/v1/leads/{leadId}"))["score"]!.GetValue<int>().ShouldBeGreaterThan(50);
        await GetAsync(client, "/api/v1/leads?sortBy=score&minScore=10");

        var converted = await client.PostAsJsonAsync($"/api/v1/leads/{leadId}/convert",
            new { createCompany = true, createDeal = true, dealAmount = 25000, currency = "USD" });
        var conversion = JsonNode.Parse(await converted.Content.ReadAsStringAsync())!;
        converted.StatusCode.ShouldBe(HttpStatusCode.OK, conversion.ToJsonString());
        var dealId = conversion["dealId"]!.GetValue<Guid>();
        var contactId = conversion["contactId"]!.GetValue<Guid>();

        // Quote line from the seeded catalog.
        var products = await GetAsync(client, "/api/v1/products");
        var productId = products["items"]![0]!["id"]!.GetValue<Guid>();
        await OkAsync(client.PostAsJsonAsync($"/api/v1/deals/{dealId}/line-items", new { productId, quantity = 10, discountPercent = 5 }));

        var deal = await GetAsync(client, $"/api/v1/deals/{dealId}");
        deal["lineItems"]!.AsArray().Count.ShouldBe(1);

        // Move through the pipeline, then win.
        var pipelines = await GetAsync(client, "/api/v1/pipelines");
        var stageId = pipelines[0]!["stages"]![1]!["id"]!.GetValue<Guid>();
        await OkAsync(client.PatchAsJsonAsync($"/api/v1/deals/{dealId}/stage", new { stageId }));
        await OkAsync(client.PostAsync($"/api/v1/deals/{dealId}/win", null));
        (await GetAsync(client, $"/api/v1/deals/{dealId}"))["status"]!.GetValue<string>().ShouldBe("Won");

        await GetAsync(client, "/api/v1/deals?status=Won&sortBy=amount");
        await GetAsync(client, "/api/v1/deals/board");
        await GetAsync(client, $"/api/v1/contacts/{contactId}");
        await GetAsync(client, $"/api/v1/campaigns");
        await GetAsync(client, "/api/v1/dashboard");
    }

    [Fact]
    public async Task Service_flow_ticket_activity_notification()
    {
        var client = await ClientAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var me = await GetAsync(client, "/api/v1/auth/me");
        var myId = me["id"]!.GetValue<Guid>();

        var contactId = await CreateAsync(client, "/api/v1/contacts", new
        {
            firstName = "Omar", lastName = $"Ali{suffix}", email = $"omar.{suffix}@example.com", source = "Website", tags = new[] { "VIP" }
        });

        var ticketId = await CreateAsync(client, "/api/v1/tickets", new { subject = $"Cannot log in {suffix}", priority = "Urgent", contactId });
        await OkAsync(client.PatchAsJsonAsync($"/api/v1/tickets/{ticketId}/assignee", new { assigneeId = myId }));
        await OkAsync(client.PatchAsJsonAsync($"/api/v1/tickets/{ticketId}/status", new { status = "InProgress" }, Json));
        (await GetAsync(client, $"/api/v1/tickets/{ticketId}"))["number"]!.GetValue<string>().ShouldStartWith("TCK-");
        await GetAsync(client, "/api/v1/tickets?priority=Urgent");
        await GetAsync(client, "/api/v1/tickets?slaBreachedOnly=true");

        var activityId = await CreateAsync(client, "/api/v1/activities", new
        {
            type = "Call", subject = "Follow-up call", priority = "High", dueAtUtc = DateTime.UtcNow.AddHours(-1), contactId
        });
        var timeline = await GetAsync(client, $"/api/v1/activities?contactId={contactId}");
        timeline["items"]![0]!["isOverdue"]!.GetValue<bool>().ShouldBeTrue();
        await OkAsync(client.PostAsJsonAsync($"/api/v1/activities/{activityId}/complete", new { completed = true }));
        await GetAsync(client, "/api/v1/activities?mine=true&overdueOnly=true");

        await GetAsync(client, "/api/v1/notifications?pageSize=5");
        await OkAsync(client.PostAsJsonAsync("/api/v1/notifications/read", new { ids = (Guid[]?)null }));
        await GetAsync(client, "/api/v1/audit-logs?entityName=Ticket");
        await GetAsync(client, $"/api/v1/search?term={suffix}");
    }

    [Fact]
    public async Task Admin_and_platform_endpoints()
    {
        var client = await ClientAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];

        var teamId = await CreateAsync(client, "/api/v1/teams", new { name = $"Team {suffix}" });
        await CreateAsync(client, "/api/v1/users", new
        {
            email = $"rep.{suffix}@example.com", fullName = "Sales Rep", password = "Passw0rd!", role = "SalesRep", teamId
        });
        await GetAsync(client, "/api/v1/users?role=SalesRep");
        await GetAsync(client, "/api/v1/teams");

        var webhook = await client.PostAsJsonAsync("/api/v1/webhooks", new { url = "https://example.com/hook", events = new[] { "deal.won" } });
        webhook.StatusCode.ShouldBe(HttpStatusCode.OK);
        await GetAsync(client, "/api/v1/webhooks");

        var companyId = await CreateAsync(client, "/api/v1/companies", new { name = $"Upload Co {suffix}" });
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent("hello"u8.ToArray());
        file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(file, "file", "notes.txt");
        await OkAsync(client.PostAsync($"/api/v1/attachments?entityType=Company&entityId={companyId}", form));
        (await GetAsync(client, $"/api/v1/attachments?entityType=Company&entityId={companyId}")).AsArray().Count.ShouldBe(1);

        var export = await client.PostAsJsonAsync("/api/v1/contacts/export", new { });
        export.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }
}
