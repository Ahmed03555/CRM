using System.Net;
using Crm.Retail.Core;
using Crm.Retail.Security;
using Crm.Retail.Server;

var options = ServerOptions.Parse(args);
if (options.Help) { ServerOptions.PrintHelp(); return; }
var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsEnvironment("Testing") && builder.Configuration["Retail:DataDirectory"] is { Length: > 0 } testDataDirectory)
{
    options.DataDirectory = Path.GetFullPath(testDataDirectory);
}
var ownerPublicKey = OwnerKey.PinnedPublicKeyPem;
#if !RETAIL_PRODUCTION
if (builder.Environment.IsEnvironment("Testing") && builder.Configuration["Retail:TestOwnerPublicKey"] is { Length: > 0 } testKey)
{
    ownerPublicKey = testKey;
}
#endif
Directory.CreateDirectory(options.DataDirectory);
var metadata = new MetadataStore(Path.Combine(options.DataDirectory, options.Demo ? "demo.sqlite" : "server.sqlite"));
var license = new LicenseService(metadata, ownerPublicKey);
var sessions = new SessionManager(metadata, license);
var store = new Lazy<IRetailStore>(() => StoreFactory.Create(metadata.DatabasePath));

if (options.Demo)
{
    if (!metadata.IsConfigured)
    {
        var demoSetup = new SetupRequest("admin", "MizanDemo123!", "ميزان CRM - تجريبي", OwnerKey.PinnedPublicKeyPem);
        if (!metadata.TryBootstrap(demoSetup, Guid.NewGuid().ToString("D"))) throw new InvalidOperationException("تعذر إنشاء قاعدة العرض التجريبي");
        store.Value.SaveBusinessSettings(new BusinessSettings(demoSetup.BusinessName), "system:demo");
        try { store.Value.SeedDemo(); } catch (InvalidOperationException) { /* Core may be restored after server package deployment. */ }
    }
}

var urls = options.Urls ?? (options.Demo ? "http://127.0.0.1:5271" : (Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ?? "http://127.0.0.1:5271"));
builder.WebHost.UseUrls(urls);
builder.Services.AddSingleton(metadata);
builder.Services.AddSingleton(license);
builder.Services.AddSingleton(sessions);
builder.Services.AddSingleton(store);
builder.Services.AddSingleton(options);
var app = builder.Build();

#if !RETAIL_PRODUCTION
if (app.Environment.IsEnvironment("Testing") && builder.Configuration["Retail:TestRemoteAddress"] is { Length: > 0 } testRemoteAddress && IPAddress.TryParse(testRemoteAddress, out var parsedTestRemoteAddress))
{
    app.Use((HttpContext context, Func<Task> next) =>
    {
        context.Connection.RemoteIpAddress = parsedTestRemoteAddress;
        return next();
    });
}
#endif

app.Use(async (context, next) =>
{
    try { await next(); }
    catch (RetailValidationException ex) { await JsonError(context, 400, ex.Message); }
    catch (ArgumentException ex) { await JsonError(context, 400, ex.Message); }
    catch (UnauthorizedAccessException ex) { await JsonError(context, 401, ex.Message); }
    catch (ForbiddenException ex) { await JsonError(context, 403, ex.Message); }
    catch (InvalidOperationException ex) when (ex.Message.Contains("SqliteRetailStore", StringComparison.Ordinal)) { await JsonError(context, 503, "مخزن البيانات غير متاح"); }
    catch (Exception) { await JsonError(context, 500, "حدث خطأ داخلي غير متوقع"); }
});

app.MapGet("/api/status", () => Results.Ok(new ServerStatus(metadata.IsConfigured, license.InstallationId)));
app.MapGet("/api/license", () => Results.Ok(license.Check()));
app.MapGet("/api/owner-public-key", () => Results.Text(ownerPublicKey, "text/plain"));
app.MapPost("/api/setup", (HttpContext ctx, SetupRequest? request) =>
{
    RequireLoopback(ctx);
    if (metadata.IsConfigured) throw new RetailValidationException("تمت تهيئة الخادم مسبقاً");
    if (request is null) throw new RetailValidationException("بيانات التهيئة ناقصة");
    ValidateSetup(request, ownerPublicKey);
    var installation = Guid.NewGuid().ToString("D");
    if (!metadata.TryBootstrap(request, installation)) throw new RetailValidationException("تمت التهيئة من جهاز آخر");
    store.Value.SaveBusinessSettings(new BusinessSettings(request.BusinessName.Trim()), "system:setup");
    return Results.Ok(new ServerStatus(true, installation));
});

app.MapPost("/api/auth/login", (HttpContext ctx, LoginRequest? request) =>
{
    var username = request?.Username?.Trim() ?? "<missing>";
    var sourceIp = ctx.Connection.RemoteIpAddress?.ToString() ?? "<unknown>";
    if (!sessions.AllowHttpAttempt(sourceIp, username)) throw new UnauthorizedAccessException("محاولات الدخول كثيرة؛ حاول لاحقاً");
    if (request is null || string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.DeviceId)) throw new UnauthorizedAccessException("بيانات الدخول غير صحيحة");
    var result = sessions.Login(request, options.Demo);
    var status = license.Check();
    return Results.Ok(new LoginResponse(result.Token, result.User.Username, result.User.Role, license.InstallationId, options.Demo ? "demo" : status.Message));
});
app.MapPost("/api/auth/logout", (HttpContext ctx) => { RequireUser(ctx); sessions.Logout(Bearer(ctx)); return Results.Ok(); });

app.MapGet("/api/snapshot", (HttpContext ctx) => { RequireUser(ctx); return Results.Ok(store.Value.GetSnapshot()); });
app.MapGet("/api/business", (HttpContext ctx) => { RequireUser(ctx); return Results.Ok(store.Value.GetBusinessSettings()); });
app.MapPut("/api/business", (HttpContext ctx, BusinessSettings? value) => { var u = RequireAdminMaintenance(ctx); if (value is null) throw new RetailValidationException("بيانات النشاط ناقصة"); store.Value.SaveBusinessSettings(value, u.Username); metadata.Audit(u.Username, "business.update", "business settings"); return Results.Ok(value); });
app.MapPost("/api/customers", (HttpContext ctx, Customer? value) => { var u = RequireRole(ctx, "cashier", "manager", "admin"); if (value is null) throw new RetailValidationException("بيانات العميل ناقصة"); store.Value.SaveCustomer(value, u.Username); return Results.Ok(value); });
app.MapPost("/api/suppliers", (HttpContext ctx, Supplier? value) => { var u = RequireRole(ctx, "manager", "admin"); if (value is null) throw new RetailValidationException("بيانات المورد ناقصة"); store.Value.SaveSupplier(value, u.Username); return Results.Ok(value); });
app.MapPost("/api/branches", (HttpContext ctx, Branch? value) => { var u = RequireRole(ctx, "admin"); if (value is null) throw new RetailValidationException("بيانات الفرع ناقصة"); store.Value.SaveBranch(value, u.Username); return Results.Ok(value); });
app.MapPost("/api/products", (HttpContext ctx, Product? value) => { var u = RequireRole(ctx, "manager", "admin"); if (value is null) throw new RetailValidationException("بيانات المنتج ناقصة"); store.Value.SaveProduct(value, u.Username); return Results.Ok(value); });
app.MapPost("/api/stock/adjust", (HttpContext ctx, StockAdjustment? value) => { var u = RequireRole(ctx, "manager", "admin"); if (value is null) throw new RetailValidationException("بيانات حركة المخزون ناقصة"); store.Value.AdjustStock(value, u.Username); return Results.Ok(); });
app.MapPost("/api/invoices", (HttpContext ctx, InvoiceRequest? value) => { var u = RequireRole(ctx, "cashier", "manager", "admin"); if (value is null) throw new RetailValidationException("بيانات الفاتورة ناقصة"); return Results.Ok(store.Value.CreateInvoice(value, u.Username)); });
app.MapPost("/api/invoices/{id}/return", (HttpContext ctx, string id) => { var u = RequireRole(ctx, "cashier", "manager", "admin"); return Results.Ok(store.Value.ReturnInvoice(id, u.Username)); });
app.MapPost("/api/payments", (HttpContext ctx, PaymentRequest? value) => { var u = RequireRole(ctx, "cashier", "manager", "admin"); if (value is null) throw new RetailValidationException("بيانات الدفعة ناقصة"); return Results.Ok(store.Value.AddPayment(value, u.Username)); });
app.MapPost("/api/purchases", (HttpContext ctx, PurchaseRequest? value) => { var u = RequireRole(ctx, "manager", "admin"); if (value is null) throw new RetailValidationException("بيانات المشتريات ناقصة"); return Results.Ok(store.Value.CreatePurchase(value, u.Username)); });
app.MapPost("/api/expenses", (HttpContext ctx, Expense? value) => { var u = RequireRole(ctx, "manager", "admin"); if (value is null) throw new RetailValidationException("بيانات المصروف ناقصة"); store.Value.SaveExpense(value, u.Username); return Results.Ok(value); });
app.MapPost("/api/deals", (HttpContext ctx, Deal? value) => { var u = RequireRole(ctx, "manager", "admin"); if (value is null) throw new RetailValidationException("بيانات الفرصة ناقصة"); store.Value.SaveDeal(value, u.Username); return Results.Ok(value); });
app.MapGet("/api/users", (HttpContext ctx) => { RequireAdminMaintenance(ctx); return Results.Ok(metadata.ListUsers()); });
app.MapPost("/api/users", (HttpContext ctx, CreateUserRequest? value) => { var u = RequireAdminMaintenance(ctx); if (value is null) throw new RetailValidationException("بيانات المستخدم ناقصة"); CreateUser(metadata, value); return Results.Ok(new UserInfo(metadata.FindUser(value.Username)!.Id, value.Username, value.Role, true)); });
app.MapPost("/api/activate", (HttpContext ctx, ActivationRequest? value) => { var u = RequireAdminMaintenance(ctx); if (value is null || string.IsNullOrWhiteSpace(value.Key)) throw new RetailValidationException("مفتاح التفعيل ناقص"); license.Activate(value.Key, u.Username); return Results.Ok(license.Check()); });
app.MapPost("/api/backup", (HttpContext ctx) =>
{
    var u = RequireAdminMaintenance(ctx);
    var path = Path.Combine(Path.GetTempPath(), $"crm-backup-{Guid.NewGuid():N}.sqlite");
    store.Value.Backup(path);
    var bytes = File.ReadAllBytes(path); File.Delete(path);
    metadata.Audit(u.Username, "backup", "sqlite backup");
    return Results.File(bytes, "application/octet-stream", $"crm-backup-{DateTime.UtcNow:yyyyMMddHHmmss}.sqlite");
});

app.Run();

static async Task JsonError(HttpContext context, int code, string message)
{
    if (context.Response.HasStarted) return;
    context.Response.StatusCode = code; context.Response.ContentType = "application/json; charset=utf-8";
    await context.Response.WriteAsJsonAsync(new { message });
}
static void RequireLoopback(HttpContext context)
{
    var ip = context.Connection.RemoteIpAddress;
    if (ip is null || !IPAddress.IsLoopback(ip)) throw new ForbiddenException("تهيئة الخادم مسموحة من الجهاز المحلي فقط");
}
static SessionUser RequireUser(HttpContext context)
{
    var token = Bearer(context); if (string.IsNullOrWhiteSpace(token)) throw new UnauthorizedAccessException("مصادقة مطلوبة");
    var user = context.RequestServices.GetRequiredService<SessionManager>().Authenticate(token) ?? throw new UnauthorizedAccessException("جلسة غير صالحة أو منتهية");
    return user;
}
static SessionUser RequireAdminMaintenance(HttpContext context)
{
    var user = RequireUser(context);
    if (!string.Equals(user.Role, "admin", StringComparison.OrdinalIgnoreCase)) throw new ForbiddenException("لا تملك صلاحية هذه العملية");
    return user;
}
static SessionUser RequireRole(HttpContext context, params string[] roles)
{
    var user = RequireUser(context); if (!roles.Contains(user.Role, StringComparer.OrdinalIgnoreCase)) throw new ForbiddenException("لا تملك صلاحية هذه العملية");
    var options = context.RequestServices.GetRequiredService<ServerOptions>();
    if (options.Demo) return user;
    var license = context.RequestServices.GetRequiredService<LicenseService>();
    if (!license.Check().Active) throw new ForbiddenException("الترخيص غير فعال؛ يلزم تفعيل ترخيص قبل الكتابة");
    if (!context.RequestServices.GetRequiredService<SessionManager>().IsDeviceAllowed(user)) throw new ForbiddenException("الجهاز غير مسموح به ضمن عدد أجهزة الترخيص");
    return user;
}
static string Bearer(HttpContext context)
{
    var value = context.Request.Headers.Authorization.ToString(); return value.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? value[7..].Trim() : "";
}
static void ValidateSetup(SetupRequest request, string ownerPublicKey)
{
    if (string.IsNullOrWhiteSpace(request.Username) || request.Username.Length is < 3 or > 64 || request.Username.Any(char.IsWhiteSpace)) throw new RetailValidationException("اسم المستخدم غير صالح");
    PasswordSecurity.Validate(request.Password);
    if (string.IsNullOrWhiteSpace(request.BusinessName) || request.BusinessName.Length > 200) throw new RetailValidationException("اسم النشاط غير صالح");
    if (string.Concat(ownerPublicKey.Where(c => !char.IsWhiteSpace(c))) != string.Concat(request.PublicKeyPem.Where(c => !char.IsWhiteSpace(c)))) throw new RetailValidationException("المفتاح العام لا يطابق مفتاح المالك المثبت");
}
static void CreateUser(MetadataStore metadata, CreateUserRequest request)
{
    if (string.IsNullOrWhiteSpace(request.Username) || request.Username.Length is < 3 or > 64 || request.Username.Any(char.IsWhiteSpace)) throw new RetailValidationException("اسم المستخدم غير صالح");
    if (request.Role is not ("admin" or "manager" or "cashier")) throw new RetailValidationException("الدور غير صالح");
    PasswordSecurity.Validate(request.Password); var hash = PasswordSecurity.Create(request.Password, out var salt); metadata.AddUser(Guid.NewGuid().ToString("N"), request.Username.Trim(), hash, salt, PasswordSecurity.Iterations, request.Role, true);
}

public sealed class ForbiddenException(string message) : Exception(message);
public sealed class ServerOptions
{
    public string DataDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, "data");
    public string? Urls { get; set; }
    public bool Demo { get; set; }
    public bool Help { get; set; }
    public static ServerOptions Parse(string[] args)
    {
        var result = new ServerOptions();
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--help": case "-h": result.Help = true; break;
                case "--demo": result.Demo = true; break;
                case "--data-dir" when i + 1 < args.Length: result.DataDirectory = Path.GetFullPath(args[++i]); break;
                case "--urls" when i + 1 < args.Length: result.Urls = args[++i]; break;
                case var arg when arg.StartsWith("--urls=", StringComparison.OrdinalIgnoreCase): result.Urls = arg[7..]; break;
                case "--environment": case "--contentRoot": case "--applicationName" when i + 1 < args.Length: i++; break;
                case var arg when arg.StartsWith("--environment=", StringComparison.OrdinalIgnoreCase): break;
                case var arg when arg.StartsWith("--contentRoot=", StringComparison.OrdinalIgnoreCase): break;
                case var arg when arg.StartsWith("--applicationName=", StringComparison.OrdinalIgnoreCase): break;
                case var arg when arg.StartsWith("--Retail=", StringComparison.OrdinalIgnoreCase): break;
                case var arg when arg.StartsWith("--Retail:", StringComparison.OrdinalIgnoreCase): break;
                default: throw new ArgumentException($"خيار غير معروف: {args[i]}");
            }
        }
#if !DEBUG
        if (result.Demo) throw new ArgumentException("--demo غير متاح في إصدار Release");
#endif
        if (result.Demo && !AreLoopbackUrls(result.Urls)) throw new ArgumentException("الوضع التجريبي محلي فقط ولا يقبل عنواناً غير loopback");
        return result;
    }
    private static bool AreLoopbackUrls(string? urls)
    {
        if (string.IsNullOrWhiteSpace(urls)) return true;
        foreach (var value in urls.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)) return false;
            if (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) continue;
            if (!IPAddress.TryParse(uri.Host, out var ip) || !IPAddress.IsLoopback(ip)) return false;
        }
        return true;
    }
    public static void PrintHelp() => Console.WriteLine("خادم ميزان CRM\n  --data-dir PATH  مجلد قاعدة بيانات SQLite\n  --urls URLS       عناوين الاستماع؛ الوضع العادي افتراضياً 127.0.0.1:5271\n  --demo            تشغيل تجريبي محلي فقط (Debug فقط)\n  --help            عرض هذه المساعدة\n\nاضبط --urls http://0.0.0.0:5271 صراحةً لخادم LAN موثوق، أو استخدم ASPNETCORE_URLS في الوضع العادي. HTTPS يفضّل عبر reverse proxy.");
}

public partial class Program { }
