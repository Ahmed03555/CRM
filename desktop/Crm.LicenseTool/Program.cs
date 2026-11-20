using System.Security.Cryptography;
using Crm.Retail.Core;
using Crm.Retail.Security;

const string Usage = "أداة مالك ترخيص ميزان CRM\n\n" +
                     "  keygen --out PATH\n" +
                     "  issue --private PATH --installation ID --customer NAME --plan month|year --devices N --out PATH\n" +
                     "  verify --public PATH --license PATH --installation ID\n" +
                     "  --help\n\n" +
                     "المفتاح الخاص لا يوضع في حزمة الخادم أو العميل ولا يُستبدل ملف موجود.";

try
{
    if (args.Length == 0 || args.Contains("--help") || args.Contains("-h")) { Console.WriteLine(Usage); return; }
    switch (args[0].ToLowerInvariant())
    {
        case "keygen": Keygen(args); break;
        case "issue": Issue(args); break;
        case "verify": Verify(args); break;
        default: throw new CliException("أمر غير معروف. استخدم --help");
    }
    return;
}
catch (CliException ex) { Console.Error.WriteLine($"خطأ: {ex.Message}"); Environment.ExitCode = 2; }
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or ArgumentException)
{ Console.Error.WriteLine($"خطأ: {ex.Message}"); Environment.ExitCode = 3; }

static void Keygen(string[] args)
{
    var dir = Required(args, "--out"); var privatePath = Path.Combine(dir, "private.pem"); var publicPath = Path.Combine(dir, "public.pem");
    if (File.Exists(privatePath) || File.Exists(publicPath)) throw new CliException("لن يتم الكتابة فوق مفاتيح موجودة");
    Directory.CreateDirectory(dir); var pair = LicenseCrypto.GenerateKeyPair(); WriteNew(privatePath, pair.PrivatePem); WriteNew(publicPath, pair.PublicPem); Restrict(privatePath, 0x180); Restrict(publicPath, 0x1A4);
    Console.WriteLine($"تم إنشاء المفتاح الخاص: {privatePath}\nتم إنشاء المفتاح العام: {publicPath}");
}

static void Issue(string[] args)
{
    var privatePath = Required(args, "--private"); var installation = Required(args, "--installation"); var customer = Required(args, "--customer"); var plan = Required(args, "--plan").ToLowerInvariant(); var output = Required(args, "--out");
    if (!File.Exists(privatePath)) throw new CliException("ملف المفتاح الخاص غير موجود");
    if (File.Exists(output)) throw new CliException("لن يتم الكتابة فوق ملف ترخيص موجود");
    if (string.IsNullOrWhiteSpace(installation) || string.IsNullOrWhiteSpace(customer) || plan is not ("month" or "year")) throw new CliException("بيانات الإصدار غير صالحة");
    if (!int.TryParse(Required(args, "--devices"), out var devices) || devices < 1 || devices > 100000) throw new CliException("عدد الأجهزة يجب أن يكون رقماً موجباً");
    var issued = DateTimeOffset.UtcNow; var expires = plan == "month" ? issued.AddMonths(1) : issued.AddYears(1); var payload = new LicensePayload(installation, customer, issued, expires, devices, plan, $"LIC-{Guid.NewGuid():N}");
    var signed = LicenseCrypto.Sign(payload, File.ReadAllText(privatePath)); Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!); WriteNew(output, signed + Environment.NewLine); Restrict(output, 0x1A4); Console.WriteLine($"تم إصدار الترخيص {payload.LicenseId} حتى {payload.ExpiresAt:O}");
}

static void Verify(string[] args)
{
    var publicPath = Required(args, "--public"); var licensePath = Required(args, "--license"); var installation = Required(args, "--installation");
    if (!LicenseCrypto.TryVerify(File.ReadAllText(licensePath).Trim(), File.ReadAllText(publicPath), installation, out var payload, out var message)) throw new CliException(message);
    Console.WriteLine($"فعال: {payload!.LicenseId}\nالعميل: {payload.Customer}\nالخطة: {payload.Plan}\nينتهي: {payload.ExpiresAt:O}\nالأجهزة: {payload.MaxDevices}");
}

static string Required(string[] args, string name)
{
    var i = Array.IndexOf(args, name); if (i < 0 || i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1])) throw new CliException($"المعامل مطلوب: {name}"); return args[i + 1];
}
static void WriteNew(string path, string content) { using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None); using var writer = new StreamWriter(stream); writer.Write(content); }
static void Restrict(string path, int mode) { if (!OperatingSystem.IsWindows()) try { File.SetUnixFileMode(path, (UnixFileMode)mode); } catch (PlatformNotSupportedException) { } }
sealed class CliException(string message) : Exception(message);
