using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Crm.Retail.Core;

namespace Crm.Desktop.Services;

public sealed class LocalConfig
{
    public string ServerUrl { get; set; } = "http://127.0.0.1:5271";
    public string DeviceId { get; set; } = Guid.NewGuid().ToString("N");
}

public static class LocalConfigStore
{
    private static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MizanCRM");
    private static readonly string FilePath = Path.Combine(Folder, "config.json");
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static LocalConfig Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var value = JsonSerializer.Deserialize<LocalConfig>(File.ReadAllText(FilePath), Options);
                if (value is not null)
                {
                    if (string.IsNullOrWhiteSpace(value.ServerUrl)) value.ServerUrl = "http://127.0.0.1:5271";
                    if (string.IsNullOrWhiteSpace(value.DeviceId)) value.DeviceId = Guid.NewGuid().ToString("N");
                    return value;
                }
            }
        }
        catch { }
        return new LocalConfig();
    }

    public static void Save(LocalConfig config)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(config, Options));
    }
}

public sealed class ApiException(string message, HttpStatusCode statusCode = HttpStatusCode.BadRequest) : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}

public sealed class ApiClient : IDisposable
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };
    public LocalConfig Config { get; }
    public string? Token { get; private set; }
    public string? Username { get; private set; }
    public string? Role { get; private set; }
    public string? InstallationId { get; private set; }
    public string BaseUrl => Config.ServerUrl.TrimEnd('/');

    public ApiClient(LocalConfig config) => Config = config;

    public bool SetServerUrl(string value)
    {
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new ApiException("عنوان السيرفر غير صالح. استخدم عنواناً يبدأ بـ http:// أو https://.");
        var next = uri.ToString().TrimEnd('/');
        var changed = !string.Equals(Config.ServerUrl.TrimEnd('/'), next, StringComparison.OrdinalIgnoreCase);
        if (changed) Logout();
        Config.ServerUrl = next;
        LocalConfigStore.Save(Config);
        return changed;
    }

    public async Task<ServerStatus> StatusAsync(CancellationToken cancellationToken = default) => await GetAsync<ServerStatus>("/api/status", false, cancellationToken);
    public async Task<LicenseStatus> LicenseAsync(CancellationToken cancellationToken = default) => await GetAsync<LicenseStatus>("/api/license", false, cancellationToken);
    public async Task<string> OwnerPublicKeyAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, BaseUrl + "/api/owner-public-key");
        AddHeaders(request, false);
        using var response = await SendAsync(request, cancellationToken);
        var value = await response.Content.ReadAsStringAsync(cancellationToken);
        return value.Trim();
    }
    public async Task SetupAsync(SetupRequest request, CancellationToken cancellationToken = default) => await PostNoContentAsync("/api/setup", request, false, cancellationToken);

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var response = await PostAsync<LoginResponse>("/api/auth/login", request, false, cancellationToken);
        Token = response.Token;
        Username = response.Username;
        Role = response.Role;
        InstallationId = response.InstallationId;
        return response;
    }

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(Token)) await PostNoContentAsync("/api/auth/logout", new { }, true, cancellationToken);
        }
        finally { Logout(); }
    }

    public void Logout() { Token = null; Username = null; Role = null; InstallationId = null; }
    public Task<RetailSnapshot> SnapshotAsync(CancellationToken cancellationToken = default) => GetAsync<RetailSnapshot>("/api/snapshot", true, cancellationToken);
    public Task<BusinessSettings> BusinessAsync(CancellationToken cancellationToken = default) => GetAsync<BusinessSettings>("/api/business", true, cancellationToken);
    public Task SaveBusinessAsync(BusinessSettings value, CancellationToken cancellationToken = default) => PutNoContentAsync("/api/business", value, cancellationToken);
    public Task<Customer> SaveCustomerAsync(Customer value, CancellationToken cancellationToken = default) => PostAsync<Customer>("/api/customers", value, true, cancellationToken);
    public Task<Supplier> SaveSupplierAsync(Supplier value, CancellationToken cancellationToken = default) => PostAsync<Supplier>("/api/suppliers", value, true, cancellationToken);
    public Task<Branch> SaveBranchAsync(Branch value, CancellationToken cancellationToken = default) => PostAsync<Branch>("/api/branches", value, true, cancellationToken);
    public Task<Product> SaveProductAsync(Product value, CancellationToken cancellationToken = default) => PostAsync<Product>("/api/products", value, true, cancellationToken);
    public Task AdjustStockAsync(StockAdjustment value, CancellationToken cancellationToken = default) => PostNoContentAsync("/api/stock/adjust", value, true, cancellationToken);
    public Task<Invoice> SaveInvoiceAsync(InvoiceRequest value, CancellationToken cancellationToken = default) => PostAsync<Invoice>("/api/invoices", value, true, cancellationToken);
    public Task<Invoice> ReturnInvoiceAsync(string id, CancellationToken cancellationToken = default) => PostAsync<Invoice>($"/api/invoices/{Uri.EscapeDataString(id)}/return", new { }, true, cancellationToken);
    public Task<Invoice> AddPaymentAsync(PaymentRequest value, CancellationToken cancellationToken = default) => PostAsync<Invoice>("/api/payments", value, true, cancellationToken);
    public Task<Purchase> SavePurchaseAsync(PurchaseRequest value, CancellationToken cancellationToken = default) => PostAsync<Purchase>("/api/purchases", value, true, cancellationToken);
    public Task<Expense> SaveExpenseAsync(Expense value, CancellationToken cancellationToken = default) => PostAsync<Expense>("/api/expenses", value, true, cancellationToken);
    public Task<Deal> SaveDealAsync(Deal value, CancellationToken cancellationToken = default) => PostAsync<Deal>("/api/deals", value, true, cancellationToken);
    public Task ActivateAsync(ActivationRequest value, CancellationToken cancellationToken = default) => PostNoContentAsync("/api/activate", value, true, cancellationToken);
    public Task<List<UserInfo>> UsersAsync(CancellationToken cancellationToken = default) => GetAsync<List<UserInfo>>("/api/users", true, cancellationToken);
    public Task<UserInfo> CreateUserAsync(CreateUserRequest value, CancellationToken cancellationToken = default) => PostAsync<UserInfo>("/api/users", value, true, cancellationToken);

    public async Task<byte[]> BackupAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, BaseUrl + "/api/backup");
        AddHeaders(request, true);
        using var response = await SendAsync(request, cancellationToken);
        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    private async Task<T> GetAsync<T>(string path, bool auth, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, BaseUrl + path);
        AddHeaders(request, auth);
        using var response = await SendAsync(request, cancellationToken);
        var value = await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken);
        return value ?? throw new ApiException("استجابة السيرفر فارغة.", response.StatusCode);
    }

    private async Task<T> PostAsync<T>(string path, object body, bool auth, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, BaseUrl + path) { Content = JsonContent.Create(body, options: Json) };
        AddHeaders(request, auth);
        using var response = await SendAsync(request, cancellationToken);
        var value = await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken);
        return value ?? throw new ApiException("استجابة السيرفر فارغة.", response.StatusCode);
    }

    private Task PostNoContentAsync(string path, object body, bool auth, CancellationToken cancellationToken) => SendBodyAsync(HttpMethod.Post, path, body, auth, cancellationToken);
    private Task PutNoContentAsync(string path, object body, CancellationToken cancellationToken) => SendBodyAsync(HttpMethod.Put, path, body, true, cancellationToken);

    private async Task SendBodyAsync(HttpMethod method, string path, object body, bool auth, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, BaseUrl + path) { Content = JsonContent.Create(body, options: Json) };
        AddHeaders(request, auth);
        using var response = await SendAsync(request, cancellationToken);
    }

    private void AddHeaders(HttpRequestMessage request, bool auth)
    {
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add("X-Device-Id", Config.DeviceId);
        if (auth && !string.IsNullOrWhiteSpace(Token)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.IsSuccessStatusCode) return response;
            var message = "تعذر تنفيذ الطلب.";
            try
            {
                var error = await response.Content.ReadFromJsonAsync<ApiError>(Json, cancellationToken);
                if (!string.IsNullOrWhiteSpace(error?.Message)) message = error.Message;
            }
            catch { }
            var statusCode = response.StatusCode;
            response.Dispose();
            throw new ApiException(message, statusCode);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ApiException("انتهت مهلة الاتصال بالسيرفر. تحقق من العنوان والشبكة.", HttpStatusCode.RequestTimeout);
        }
        catch (HttpRequestException)
        {
            throw new ApiException("لا يمكن الوصول إلى السيرفر. تحقق من الاتصال وعنوان السيرفر.", HttpStatusCode.ServiceUnavailable);
        }
    }

    private sealed record ApiError(string Message);
    public void Dispose() => _http.Dispose();
}
