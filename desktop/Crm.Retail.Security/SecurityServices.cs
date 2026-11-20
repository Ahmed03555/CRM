using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Crm.Retail.Core;

namespace Crm.Retail.Security;

public static class OwnerKey
{
    private const string ResourceName = "Crm.Retail.Security.owner-public.pem";
    private static readonly Lazy<string> Pinned = new(Load);
    public static string PinnedPublicKeyPem => Pinned.Value;
    public static bool Matches(string supplied) => Normalize(PinnedPublicKeyPem) == Normalize(supplied);
    private static string Load()
    {
        using var stream = typeof(OwnerKey).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("مفتاح المالك العام المضمّن غير موجود؛ التشغيل الآمن متوقف");
        using var reader = new StreamReader(stream);
        var pem = reader.ReadToEnd().Trim();
        using var key = ECDsa.Create(); key.ImportFromPem(pem);
        if (key.KeySize != 256) throw new InvalidOperationException("مفتاح المالك ليس ECDSA P-256");
        return pem;
    }
    private static string Normalize(string pem) => string.Concat(pem.Where(c => !char.IsWhiteSpace(c)));
}

public static class LicenseCrypto
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public static (string PrivatePem, string PublicPem) GenerateKeyPair()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return (ecdsa.ExportECPrivateKeyPem(), ecdsa.ExportSubjectPublicKeyInfoPem());
    }

    public static string Sign(LicensePayload payload, string privatePem)
    {
        using var key = ECDsa.Create();
        key.ImportFromPem(privatePem);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
        var signature = key.SignData(bytes, HashAlgorithmName.SHA256);
        return $"{Base64Url(bytes)}.{Base64Url(signature)}";
    }

    public static bool TryVerify(string license, string publicPem, string expectedInstallation,
        out LicensePayload? payload, out string message, DateTimeOffset? now = null)
    {
        payload = null;
        message = "الترخيص غير صالح";
        try
        {
            var parts = license.Split('.', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) { message = "صيغة الترخيص غير صحيحة"; return false; }
            var json = FromBase64Url(parts[0]);
            var signature = FromBase64Url(parts[1]);
            using var key = ECDsa.Create();
            key.ImportFromPem(publicPem);
            if (!key.VerifyData(json, signature, HashAlgorithmName.SHA256)) { message = "توقيع الترخيص غير صحيح"; return false; }
            payload = JsonSerializer.Deserialize<LicensePayload>(json, JsonOptions);
            if (payload is null || string.IsNullOrWhiteSpace(payload.LicenseId) || string.IsNullOrWhiteSpace(payload.InstallationId))
            { message = "بيانات الترخيص ناقصة"; payload = null; return false; }
            if (!string.Equals(payload.InstallationId, expectedInstallation, StringComparison.Ordinal))
            { message = "الترخيص يخص تثبيتاً آخر"; payload = null; return false; }
            var utcNow = now ?? DateTimeOffset.UtcNow;
            if (payload.IssuedAt > utcNow.AddMinutes(5)) { message = "تاريخ إصدار الترخيص في المستقبل"; payload = null; return false; }
            if (payload.ExpiresAt <= utcNow) { message = "انتهت صلاحية الترخيص"; return false; }
            if (payload.MaxDevices < 1) { message = "عدد الأجهزة غير صالح"; payload = null; return false; }
            if (payload.Plan is not ("month" or "year")) { message = "خطة الترخيص غير صالحة"; payload = null; return false; }
            message = "فعال";
            return true;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or JsonException or ArgumentException)
        {
            message = "الترخيص غير صالح";
            payload = null;
            return false;
        }
    }

    public static string Base64Url(ReadOnlySpan<byte> bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    public static byte[] FromBase64Url(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/') + new string('=', (4 - value.Length % 4) % 4);
        return Convert.FromBase64String(padded);
    }
}

public static class PasswordSecurity
{
    public const int Iterations = 240_000;
    public static string Create(string password, out string salt)
    {
        Validate(password);
        var bytes = RandomNumberGenerator.GetBytes(16);
        salt = Convert.ToBase64String(bytes);
        return Hash(password, bytes, Iterations);
    }

    public static bool Verify(string password, string encodedHash, string encodedSalt, int iterations = Iterations)
    {
        try
        {
            var expected = Convert.FromBase64String(encodedHash);
            var salt = Convert.FromBase64String(encodedSalt);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
    }

    public static void Validate(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12 || password.Length > 256 ||
            !password.Any(char.IsUpper) || !password.Any(char.IsLower) || !password.Any(char.IsDigit))
            throw new ArgumentException("كلمة المرور يجب أن تكون 12 حرفاً على الأقل وتحتوي حروفاً كبيرة وصغيرة ورقماً");
    }

    private static string Hash(string password, byte[] salt, int iterations) =>
        Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32));
}

public static class SecureTokens
{
    public static string Create() => LicenseCrypto.Base64Url(RandomNumberGenerator.GetBytes(32));
    public static bool Equals(string left, string right)
    {
        try { return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(left), Encoding.UTF8.GetBytes(right)); }
        catch { return false; }
    }
}
