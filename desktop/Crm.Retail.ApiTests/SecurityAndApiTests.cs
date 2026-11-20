using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Linq;
using System.Threading.Tasks;
using Crm.Retail.Core;
using Crm.Retail.Security;
using Crm.Retail.Server;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Crm.Retail.ApiTests;

public sealed class LicenseSecurityTests
{
    private static (string Private, string Public, LicensePayload Payload, string Key) Fixture(DateTimeOffset? issued = null, DateTimeOffset? expires = null, string? installation = null, int maxDevices = 2)
    {
        var pair = LicenseCrypto.GenerateKeyPair(); var id = installation ?? "install-1"; var now = issued ?? DateTimeOffset.UtcNow;
        var payload = new LicensePayload(id, "عميل اختبار", now, expires ?? now.AddMonths(1), maxDevices, "month", "LIC-test");
        return (pair.PrivatePem, pair.PublicPem, payload, LicenseCrypto.Sign(payload, pair.PrivatePem));
    }

    [Fact] public void Valid_signature_is_accepted() { var f = Fixture(); Assert.True(LicenseCrypto.TryVerify(f.Key, f.Public, f.Payload.InstallationId, out _, out _)); }
    [Fact] public void Tampered_payload_is_rejected() { var f = Fixture(); var parts = f.Key.Split('.'); var tampered = LicenseCrypto.Base64Url(System.Text.Encoding.UTF8.GetBytes("{}")) + "." + parts[1]; Assert.False(LicenseCrypto.TryVerify(tampered, f.Public, f.Payload.InstallationId, out _, out _)); }
    [Fact] public void Wrong_installation_is_rejected() { var f = Fixture(); Assert.False(LicenseCrypto.TryVerify(f.Key, f.Public, "other-install", out _, out var message)); Assert.Contains("آخر", message); }
    [Fact] public void Expired_license_is_rejected() { var f = Fixture(expires: DateTimeOffset.UtcNow.AddSeconds(-1)); Assert.False(LicenseCrypto.TryVerify(f.Key, f.Public, f.Payload.InstallationId, out _, out var message)); Assert.Contains("انتهت", message); }
    [Fact] public void Future_issued_license_is_rejected() { var f = Fixture(issued: DateTimeOffset.UtcNow.AddMinutes(6)); Assert.False(LicenseCrypto.TryVerify(f.Key, f.Public, f.Payload.InstallationId, out _, out var message)); Assert.Contains("المستقبل", message); }
    [Fact] public void Invalid_device_count_is_rejected() { var f = Fixture(); var p = f.Payload with { MaxDevices = 0 }; var key = LicenseCrypto.Sign(p, f.Private); Assert.False(LicenseCrypto.TryVerify(key, f.Public, p.InstallationId, out _, out _)); }
    [Fact] public void Password_hash_uses_unique_salt_and_constant_time_verification() { var a = PasswordSecurity.Create("StrongPassword1!", out var saltA); var b = PasswordSecurity.Create("StrongPassword1!", out var saltB); Assert.NotEqual(saltA, saltB); Assert.NotEqual(a, b); Assert.True(PasswordSecurity.Verify("StrongPassword1!", a, saltA)); Assert.False(PasswordSecurity.Verify("wrong", a, saltA)); }
    [Fact] public void Opaque_tokens_are_32_bytes() { var token = SecureTokens.Create(); Assert.Equal(43, token.Length); Assert.True(SecureTokens.Equals(token, token)); Assert.False(SecureTokens.Equals(token, SecureTokens.Create())); }
}

public sealed class ApiIntegrationTests
{
    [Fact]
    public void Server_options_accept_separate_urls_and_test_host_arguments()
    {
        var options = ServerOptions.Parse(["--urls", "http://0.0.0.0:5271", "--environment", "Testing", "--Retail:DataDirectory=/tmp/crm-test"]);
        Assert.Equal("http://0.0.0.0:5271", options.Urls);
        Assert.False(options.Demo);
    }

    [Fact]
    public async Task Status_and_owner_key_are_public_without_exposing_private_material()
    {
        using var host = await TestHost.CreateAsync();
        var status = await host.Client.GetFromJsonAsync<ServerStatus>("/api/status");
        Assert.NotNull(status);
        var response = await host.Client.GetAsync("/api/owner-public-key");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        var key = await response.Content.ReadAsStringAsync();
        Assert.Equal(host.OwnerPublicKey, key);
        Assert.DoesNotContain("PRIVATE", key, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Setup_rejects_arbitrary_owner_key_and_persists_business_name_in_core_store()
    {
        using var host = await TestHost.CreateAsync();
        var wrong = LicenseCrypto.GenerateKeyPair().PublicPem;
        var invalid = await host.Client.PostAsJsonAsync("/api/setup", new SetupRequest("admin", "StrongPassword1!", "اسم الاختبار", wrong));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        await host.SetupAsync("اسم النشاط الفعلي");
        var login = await host.LoginAsync("admin", "StrongPassword1!", "device-a");
        var response = await host.GetAuthorizedAsync("/api/business", login.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var settings = await response.Content.ReadFromJsonAsync<BusinessSettings>();
        Assert.Equal("اسم النشاط الفعلي", settings?.Name);
    }

    [Fact]
    public async Task Setup_is_denied_for_non_loopback_remote_address()
    {
        using var host = await TestHost.CreateAsync(IPAddress.Parse("192.0.2.10"));
        var response = await host.Client.PostAsJsonAsync("/api/setup", new SetupRequest("admin", "StrongPassword1!", "غير مسموح", host.OwnerPublicKey));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Unlicensed_admin_cannot_write_business_data_but_can_activate_and_then_write()
    {
        using var host = await TestHost.CreateAsync();
        await host.SetupAsync("نشاط التفعيل");
        var admin = await host.LoginAsync("admin", "StrongPassword1!", "device-a");
        var product = new Product("p1", "منتج", "1001", "عام", 10, 5, 2);
        Assert.Equal(HttpStatusCode.Forbidden, (await host.PostAuthorizedAsync("/api/products", product, admin.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await host.PostAuthorizedAsync("/api/invoices", new InvoiceRequest("r1", "b1", null, [], 0), admin.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.PutAuthorizedAsync("/api/business", new BusinessSettings("إعداد صيانة"), admin.Token)).StatusCode);
        var license = host.CreateLicense(maxDevices: 2);
        var activation = await host.PostAuthorizedAsync("/api/activate", new ActivationRequest(license.Key), admin.Token);
        Assert.Equal(HttpStatusCode.OK, activation.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.PostAuthorizedAsync("/api/products", product, admin.Token)).StatusCode);
    }

    [Fact]
    public async Task Cashier_cannot_adjust_inventory()
    {
        using var host = await TestHost.CreateAsync();
        await host.SetupAsync("نشاط الصندوق");
        var admin = await host.LoginAsync("admin", "StrongPassword1!", "device-admin");
        await host.ActivateAsync(admin.Token, maxDevices: 3);
        Assert.Equal(HttpStatusCode.OK, (await host.PostAuthorizedAsync("/api/users", new CreateUserRequest("cashier", "CashierPassword1!", "cashier"), admin.Token)).StatusCode);
        var cashier = await host.LoginAsync("cashier", "CashierPassword1!", "device-cashier");
        var response = await host.PostAuthorizedAsync("/api/stock/adjust", new StockAdjustment("missing", 1, "test"), cashier.Token);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Expired_license_blocks_admin_business_writes_while_maintenance_remains_available()
    {
        using var host = await TestHost.CreateAsync();
        await host.SetupAsync("نشاط منتهي");
        var admin = await host.LoginAsync("admin", "StrongPassword1!", "device-a");
        var expired = host.CreateLicense(DateTimeOffset.UtcNow.AddHours(-2), maxDevices: 2);
        host.Metadata.SaveLicense(expired.Key, expired.Payload.LicenseId);
        Assert.False(host.License.Check().Active);
        Assert.Equal(HttpStatusCode.Forbidden, (await host.PostAuthorizedAsync("/api/products", new Product("p", "منتج", "1002", "عام", 10, 5, 1), admin.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.PutAuthorizedAsync("/api/business", new BusinessSettings("تحديث صيانة"), admin.Token)).StatusCode);
    }

    [Fact]
    public async Task Same_device_sessions_do_not_consume_extra_device_slots_and_logout_releases_slot()
    {
        using var host = await TestHost.CreateAsync();
        await host.SetupAsync("نشاط الأجهزة");
        var adminA1 = await host.LoginAsync("admin", "StrongPassword1!", "device-a");
        await host.ActivateAsync(adminA1.Token, maxDevices: 2);
        var adminA2 = await host.LoginAsync("admin", "StrongPassword1!", "device-a");
        var adminB = await host.LoginAsync("admin", "StrongPassword1!", "device-b");
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin", "StrongPassword1!", "device-c"))).StatusCode);
        await host.LogoutAsync(adminA1.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin", "StrongPassword1!", "device-c"))).StatusCode);
        await host.LogoutAsync(adminA2.Token);
        var replacement = await host.LoginAsync("admin", "StrongPassword1!", "device-c");
        Assert.False(string.IsNullOrWhiteSpace(replacement.Token));
        await host.LogoutAsync(adminB.Token);
    }

    [Fact]
    public async Task Device_outside_first_allowed_license_slots_is_denied_after_downgrade()
    {
        using var host = await TestHost.CreateAsync();
        await host.SetupAsync("نشاط التخفيض");
        var first = await host.LoginAsync("admin", "StrongPassword1!", "device-a");
        await host.ActivateAsync(first.Token, maxDevices: 2);
        var second = await host.LoginAsync("admin", "StrongPassword1!", "device-b");
        var downgraded = host.CreateLicense(maxDevices: 1);
        host.Metadata.SaveLicense(downgraded.Key, downgraded.Payload.LicenseId);
        var product = new Product("p", "منتج", "1003", "عام", 10, 5, 1);
        Assert.Equal(HttpStatusCode.Forbidden, (await host.PostAuthorizedAsync("/api/products", product, second.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.PostAuthorizedAsync("/api/products", product, first.Token)).StatusCode);
    }

    [Fact]
    public async Task Http_rate_limit_blocks_valid_login_after_rotating_device_ids_from_same_ip_and_username()
    {
        using var host = await TestHost.CreateAsync();
        await host.SetupAsync("نشاط المحاولات");
        for (var i = 0; i < 9; i++)
        {
            var response = await host.Client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin", "WrongPassword1!", $"rotating-{i}"));
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        var valid = await host.Client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin", "StrongPassword1!", "valid-after-failures"));
        Assert.Equal(HttpStatusCode.Unauthorized, valid.StatusCode);
    }

    [Fact]
    public async Task Invoice_request_is_idempotent_across_two_authenticated_devices()
    {
        using var host = await TestHost.CreateAsync();
        await host.SetupAsync("نشاط الفواتير");
        var first = await host.LoginAsync("admin", "StrongPassword1!", "device-a");
        await host.ActivateAsync(first.Token, maxDevices: 2);
        Assert.Equal(HttpStatusCode.OK, (await host.PostAuthorizedAsync("/api/branches", new Branch("b1", "الفرع"), first.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.PostAuthorizedAsync("/api/products", new Product("p1", "منتج", "1004", "عام", 10, 5, 10), first.Token)).StatusCode);
        var second = await host.LoginAsync("admin", "StrongPassword1!", "device-b");
        var invoice = new InvoiceRequest("same-request", "b1", null, [new InvoiceLineRequest("p1", 1)], 10);
        var responses = await Task.WhenAll(
            host.PostAuthorizedAsync("/api/invoices", invoice, first.Token),
            host.PostAuthorizedAsync("/api/invoices", invoice, second.Token));
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        var invoices = await Task.WhenAll(responses.Select(response => response.Content.ReadFromJsonAsync<Invoice>()));
        Assert.NotNull(invoices[0]);
        Assert.Equal(invoices[0]!.Id, invoices[1]!.Id);
    }

#if !DEBUG
    [Fact]
    public void Release_build_rejects_demo_mode() => Assert.Throws<ArgumentException>(() => ServerOptions.Parse(["--demo"]));
#endif
}

internal sealed class TestHost : IDisposable
{
    private readonly TestApplicationFactory _factory;
    private TestHost(TestApplicationFactory factory, string ownerPrivateKey)
    {
        _factory = factory;
        Client = factory.CreateClient();
        Metadata = factory.Services.GetRequiredService<MetadataStore>();
        License = factory.Services.GetRequiredService<LicenseService>();
        OwnerPrivateKey = ownerPrivateKey;
    }

    public HttpClient Client { get; }
    public MetadataStore Metadata { get; }
    public LicenseService License { get; }
    public string OwnerPrivateKey { get; }
    public string OwnerPublicKey => _factory.OwnerPublicKey;

    public static async Task<TestHost> CreateAsync(IPAddress? remoteAddress = null)
    {
        var pair = LicenseCrypto.GenerateKeyPair();
        var factory = new TestApplicationFactory(pair.PrivatePem, pair.PublicPem, remoteAddress ?? IPAddress.Loopback);
        var host = new TestHost(factory, pair.PrivatePem);
        await Task.CompletedTask;
        return host;
    }

    public async Task SetupAsync(string businessName)
    {
        var response = await Client.PostAsJsonAsync("/api/setup", new SetupRequest("admin", "StrongPassword1!", businessName, OwnerPublicKey));
        response.EnsureSuccessStatusCode();
    }

    public async Task<LoginResponse> LoginAsync(string username, string password, string device)
    {
        var response = await Client.PostAsJsonAsync("/api/auth/login", new LoginRequest(username, password, device));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
    }

    public (LicensePayload Payload, string Key) CreateLicense(DateTimeOffset? expires = null, int maxDevices = 2)
    {
        var now = DateTimeOffset.UtcNow;
        var payload = new LicensePayload(License.InstallationId, "عميل اختبار", now.AddMinutes(-1), expires ?? now.AddMonths(1), maxDevices, "month", Guid.NewGuid().ToString("N"));
        return (payload, LicenseCrypto.Sign(payload, OwnerPrivateKey));
    }

    public async Task ActivateAsync(string token, int maxDevices)
    {
        var license = CreateLicense(maxDevices: maxDevices);
        var response = await PostAuthorizedAsync("/api/activate", new ActivationRequest(license.Key), token);
        response.EnsureSuccessStatusCode();
    }

    public async Task<HttpResponseMessage> GetAuthorizedAsync(string path, string token) => await SendAuthorizedAsync(HttpMethod.Get, path, null, token);
    public async Task<HttpResponseMessage> PutAuthorizedAsync<T>(string path, T value, string token) => await SendAuthorizedAsync(HttpMethod.Put, path, value, token);
    public async Task<HttpResponseMessage> PostAuthorizedAsync<T>(string path, T value, string token) => await SendAuthorizedAsync(HttpMethod.Post, path, value, token);

    private async Task<HttpResponseMessage> SendAuthorizedAsync(HttpMethod method, string path, object? value, string token)
    {
        using var request = new HttpRequestMessage(method, path) { Content = value is null ? null : JsonContent.Create(value) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await Client.SendAsync(request);
    }

    public async Task LogoutAsync(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        (await Client.SendAsync(request)).EnsureSuccessStatusCode();
    }

    public void Dispose()
    {
        Client.Dispose();
        _factory.Dispose();
        try { Directory.Delete(_factory.DataDirectory, recursive: true); } catch { }
    }
}

internal sealed class TestApplicationFactory : WebApplicationFactory<Program>
{
    public TestApplicationFactory(string ownerPrivateKey, string ownerPublicKey, IPAddress remoteAddress)
    {
        OwnerPrivateKey = ownerPrivateKey;
        OwnerPublicKey = ownerPublicKey;
        RemoteAddress = remoteAddress;
        DataDirectory = Path.Combine(Path.GetTempPath(), "crm-api-tests", Guid.NewGuid().ToString("N"));
    }

    public string OwnerPrivateKey { get; }
    public string OwnerPublicKey { get; }
    public IPAddress RemoteAddress { get; }
    public string DataDirectory { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Retail:DataDirectory", DataDirectory);
        builder.UseSetting("Retail:TestOwnerPublicKey", OwnerPublicKey);
        builder.UseSetting("Retail:TestRemoteAddress", RemoteAddress.ToString());
    }
}
