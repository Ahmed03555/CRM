using System.Net;
using Crm.Retail.Core;
using Crm.Retail.Security;
using Microsoft.Data.Sqlite;

namespace Crm.Retail.Server;

public sealed record StoredUser(string Id, string Username, string Hash, string Salt, int Iterations, string Role, bool Active);
public sealed record SessionUser(string Id, string Username, string Role, string DeviceId, DateTimeOffset ExpiresAt);

public sealed class MetadataStore
{
    private readonly string _connectionString;
    private readonly object _gate = new();
    public string DatabasePath { get; }
    public MetadataStore(string databasePath)
    {
        DatabasePath = databasePath;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(databasePath))!);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath, Mode = SqliteOpenMode.ReadWriteCreate, Cache = SqliteCacheMode.Shared }.ToString();
        Initialize();
    }

    private SqliteConnection Open() { var c = new SqliteConnection(_connectionString); c.Open(); return c; }
    private void Initialize()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = @"PRAGMA busy_timeout=5000;
CREATE TABLE IF NOT EXISTS server_meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS server_users (id TEXT PRIMARY KEY, username TEXT NOT NULL COLLATE NOCASE UNIQUE, password_hash TEXT NOT NULL, password_salt TEXT NOT NULL, iterations INTEGER NOT NULL, role TEXT NOT NULL, active INTEGER NOT NULL);
CREATE TABLE IF NOT EXISTS server_license (id INTEGER PRIMARY KEY CHECK(id=1), license_key TEXT NOT NULL, license_id TEXT NOT NULL, installed_at TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS server_audit (id TEXT PRIMARY KEY, created_at TEXT NOT NULL, actor TEXT NOT NULL, action TEXT NOT NULL, detail TEXT NOT NULL);";
        cmd.ExecuteNonQuery();
    }
    public string? Get(string key)
    {
        lock (_gate) { using var c = Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT value FROM server_meta WHERE key=$key"; cmd.Parameters.AddWithValue("$key", key); return cmd.ExecuteScalar() as string; }
    }
    public void Set(string key, string value)
    {
        lock (_gate) { using var c = Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "INSERT INTO server_meta(key,value) VALUES($key,$value) ON CONFLICT(key) DO UPDATE SET value=excluded.value"; cmd.Parameters.AddWithValue("$key", key); cmd.Parameters.AddWithValue("$value", value); cmd.ExecuteNonQuery(); }
    }
    public bool IsConfigured => Get("installation_id") is not null && Get("public_key_pem") is not null;
    public StoredUser? FindUser(string username)
    {
        using var c = Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT id,username,password_hash,password_salt,iterations,role,active FROM server_users WHERE username=$username"; cmd.Parameters.AddWithValue("$username", username);
        using var r = cmd.ExecuteReader(); return r.Read() ? ReadUser(r) : null;
    }
    public StoredUser? FindUserById(string id)
    {
        using var c = Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT id,username,password_hash,password_salt,iterations,role,active FROM server_users WHERE id=$id"; cmd.Parameters.AddWithValue("$id", id);
        using var r = cmd.ExecuteReader(); return r.Read() ? ReadUser(r) : null;
    }
    public List<UserInfo> ListUsers()
    {
        using var c = Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT id,username,role,active FROM server_users ORDER BY username"; using var r = cmd.ExecuteReader(); var list = new List<UserInfo>(); while (r.Read()) list.Add(new UserInfo(r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt64(3) == 1)); return list;
    }
    public void AddUser(string id, string username, string hash, string salt, int iterations, string role, bool active)
    {
        using var c = Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "INSERT INTO server_users(id,username,password_hash,password_salt,iterations,role,active) VALUES($id,$username,$hash,$salt,$iterations,$role,$active)";
        cmd.Parameters.AddWithValue("$id", id); cmd.Parameters.AddWithValue("$username", username); cmd.Parameters.AddWithValue("$hash", hash); cmd.Parameters.AddWithValue("$salt", salt); cmd.Parameters.AddWithValue("$iterations", iterations); cmd.Parameters.AddWithValue("$role", role); cmd.Parameters.AddWithValue("$active", active ? 1 : 0); cmd.ExecuteNonQuery();
    }
    public void SaveLicense(string key, string licenseId)
    {
        using var c = Open(); using var tx = c.BeginTransaction(); using var cmd = c.CreateCommand(); cmd.Transaction = tx; cmd.CommandText = "INSERT INTO server_license(id,license_key,license_id,installed_at) VALUES(1,$key,$id,$at) ON CONFLICT(id) DO UPDATE SET license_key=excluded.license_key,license_id=excluded.license_id,installed_at=excluded.installed_at"; cmd.Parameters.AddWithValue("$key", key); cmd.Parameters.AddWithValue("$id", licenseId); cmd.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O")); cmd.ExecuteNonQuery(); tx.Commit();
    }
    public string? GetLicense()
    { using var c = Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT license_key FROM server_license WHERE id=1"; return cmd.ExecuteScalar() as string; }
    public void Audit(string actor, string action, string detail)
    { using var c = Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "INSERT INTO server_audit(id,created_at,actor,action,detail) VALUES($id,$at,$actor,$action,$detail)"; cmd.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N")); cmd.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O")); cmd.Parameters.AddWithValue("$actor", actor); cmd.Parameters.AddWithValue("$action", action); cmd.Parameters.AddWithValue("$detail", detail); cmd.ExecuteNonQuery(); }
    private static StoredUser ReadUser(SqliteDataReader r) => new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt32(4), r.GetString(5), r.GetInt64(6) == 1);

    public bool TryBootstrap(SetupRequest request, string installationId)
    {
        lock (_gate)
        {
            using var c = Open(); using var tx = c.BeginTransaction();
            using var check = c.CreateCommand(); check.Transaction = tx; check.CommandText = "SELECT COUNT(*) FROM server_meta WHERE key='installation_id'";
            if (Convert.ToInt32(check.ExecuteScalar()) != 0) return false;
            using var cmd = c.CreateCommand(); cmd.Transaction = tx; cmd.CommandText = "INSERT INTO server_meta(key,value) VALUES('installation_id',$install),('public_key_pem',$pem),('business_name',$name),('highest_utc',$now)"; cmd.Parameters.AddWithValue("$install", installationId); cmd.Parameters.AddWithValue("$pem", request.PublicKeyPem); cmd.Parameters.AddWithValue("$name", request.BusinessName); cmd.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O")); cmd.ExecuteNonQuery();
            var hash = PasswordSecurity.Create(request.Password, out var salt);
            using var user = c.CreateCommand(); user.Transaction = tx; user.CommandText = "INSERT INTO server_users(id,username,password_hash,password_salt,iterations,role,active) VALUES($id,$username,$hash,$salt,$iterations,'admin',1)"; user.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N")); user.Parameters.AddWithValue("$username", request.Username.Trim()); user.Parameters.AddWithValue("$hash", hash); user.Parameters.AddWithValue("$salt", salt); user.Parameters.AddWithValue("$iterations", PasswordSecurity.Iterations); user.ExecuteNonQuery(); tx.Commit(); return true;
        }
    }
}

public sealed class LicenseService
{
    private readonly MetadataStore _meta;
    private readonly string _ownerPublicKey;
    public LicenseService(MetadataStore meta, string? ownerPublicKeyOverride = null)
    {
        _meta = meta;
        _ownerPublicKey = string.IsNullOrWhiteSpace(ownerPublicKeyOverride) ? OwnerKey.PinnedPublicKeyPem : ownerPublicKeyOverride;
    }
    public string InstallationId => _meta.Get("installation_id") ?? "";
    public bool Configured => _meta.IsConfigured;
    public LicenseStatus Check()
    {
        if (!Configured) return new LicenseStatus("", false, "لم تتم تهيئة الخادم", null, 0, "", false);
        var now = DateTimeOffset.UtcNow;
        var highestText = _meta.Get("highest_utc");
        if (DateTimeOffset.TryParse(highestText, out var highest) && now < highest.AddMinutes(-5)) return new LicenseStatus(InstallationId, false, "تم رصد تراجع في ساعة الخادم؛ يلزم فحص التفعيل", null, 0, "", _meta.GetLicense() is not null);
        var key = _meta.GetLicense();
        if (string.IsNullOrWhiteSpace(key)) return new LicenseStatus(InstallationId, false, "الخادم غير مفعل", null, 0, "", false);
        var valid = LicenseCrypto.TryVerify(key, _ownerPublicKey, InstallationId, out var p, out var message, now);
        if (valid) _meta.Set("highest_utc", now.ToString("O"));
        return p is null ? new LicenseStatus(InstallationId, false, message, null, 0, "", true) : new LicenseStatus(InstallationId, valid, message, p.ExpiresAt, p.MaxDevices, p.Customer, true);
    }
    public void Activate(string key, string actor)
    {
        if (!Configured) throw new RetailValidationException("يجب تهيئة الخادم أولاً");
        if (!LicenseCrypto.TryVerify(key, _ownerPublicKey, InstallationId, out var p, out var message)) throw new RetailValidationException(message);
        _meta.SaveLicense(key, p!.LicenseId); _meta.Set("highest_utc", DateTimeOffset.UtcNow.ToString("O")); _meta.Audit(actor, "activate", p.LicenseId);
    }
}

public sealed class SessionManager
{
    private sealed record Session(string Token, SessionUser User, long Sequence);
    private sealed record AttemptWindow(int Count, DateTimeOffset StartedAt);
    private readonly Dictionary<string, Session> _sessions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, AttemptWindow> _attempts = new(StringComparer.Ordinal);
    private readonly object _sessionGate = new();
    private readonly object _attemptGate = new();
    private readonly MetadataStore _meta;
    private readonly LicenseService _license;
    private long _sequence;
    private const int MaxSessions = 2048;
    private const int MaxAttemptKeys = 4096;
    private static readonly TimeSpan AttemptWindowLength = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan AttemptRetention = TimeSpan.FromMinutes(10);
    public SessionManager(MetadataStore meta, LicenseService license) { _meta = meta; _license = license; }

    public bool AllowAttempt(string source) => AllowRateAttempt($"device:{source}");
    public bool AllowHttpAttempt(string remoteIp, string username) => AllowRateAttempt($"http:{remoteIp.Trim()}\n{username.Trim().ToUpperInvariant()}");
    private bool AllowRateAttempt(string key)
    {
        var now = DateTimeOffset.UtcNow;
        lock (_attemptGate)
        {
            foreach (var stale in _attempts.Where(x => now - x.Value.StartedAt > AttemptRetention).Select(x => x.Key).ToList()) _attempts.Remove(stale);
            while (_attempts.Count >= MaxAttemptKeys && !_attempts.ContainsKey(key))
            {
                var oldest = _attempts.MinBy(x => x.Value.StartedAt);
                if (oldest.Key is null) break;
                _attempts.Remove(oldest.Key);
            }
            if (!_attempts.TryGetValue(key, out var current) || now - current.StartedAt > AttemptWindowLength)
            {
                _attempts[key] = new AttemptWindow(1, now);
                return true;
            }
            var next = current with { Count = current.Count + 1 };
            _attempts[key] = next;
            return next.Count <= 8;
        }
    }

    public (string Token, SessionUser User) Login(LoginRequest request, bool demo)
    {
        if (!AllowAttempt(request.DeviceId + ":login")) throw new UnauthorizedAccessException("محاولات الدخول كثيرة؛ حاول لاحقاً");
        var user = _meta.FindUser(request.Username.Trim());
        if (user is null || !user.Active || !PasswordSecurity.Verify(request.Password, user.Hash, user.Salt, user.Iterations)) throw new UnauthorizedAccessException("بيانات الدخول غير صحيحة");
        lock (_sessionGate)
        {
            var now = DateTimeOffset.UtcNow;
            PruneExpiredUnsafe(now);
            var status = _license.Check();
            var existingDevices = _sessions.Values.Select(x => x.User.DeviceId).Distinct(StringComparer.Ordinal).Count();
            var knownDevice = _sessions.Values.Any(x => SecureTokens.Equals(x.User.DeviceId, request.DeviceId));
            if (!demo && !knownDevice && ((!status.Active && !string.Equals(user.Role, "admin", StringComparison.OrdinalIgnoreCase)) || (status.Active && existingDevices >= status.MaxDevices))) throw new UnauthorizedAccessException("الترخيص غير فعال أو تم بلوغ عدد الأجهزة المسموح");
            while (_sessions.Count >= MaxSessions)
            {
                var oldest = _sessions.Values.OrderBy(x => x.Sequence).FirstOrDefault();
                if (oldest is null) break;
                _sessions.Remove(oldest.Token);
            }
            var sessionUser = new SessionUser(user.Id, user.Username, user.Role, request.DeviceId, now.AddHours(8));
            var token = SecureTokens.Create();
            _sessions[token] = new Session(token, sessionUser, ++_sequence);
            return (token, sessionUser);
        }
    }

    public SessionUser? Authenticate(string token)
    {
        lock (_sessionGate)
        {
            if (!_sessions.TryGetValue(token, out var session)) return null;
            if (session.User.ExpiresAt <= DateTimeOffset.UtcNow) { _sessions.Remove(token); return null; }
            return session.User;
        }
    }

    public bool IsDeviceAllowed(SessionUser user)
    {
        lock (_sessionGate)
        {
            PruneExpiredUnsafe(DateTimeOffset.UtcNow);
            var status = _license.Check();
            if (!status.Active) return false;
            var allowed = _sessions.Values.OrderBy(x => x.Sequence).Select(x => x.User.DeviceId).Distinct(StringComparer.Ordinal).Take(status.MaxDevices);
            return allowed.Any(device => SecureTokens.Equals(device, user.DeviceId));
        }
    }

    public void Logout(string token)
    {
        lock (_sessionGate)
        {
            var match = _sessions.Keys.FirstOrDefault(key => SecureTokens.Equals(key, token));
            if (match is not null) _sessions.Remove(match);
        }
    }

    private void PruneExpiredUnsafe(DateTimeOffset now)
    {
        foreach (var item in _sessions.Where(x => x.Value.User.ExpiresAt <= now).Select(x => x.Key).ToList()) _sessions.Remove(item);
    }
}

public static class StoreFactory
{
    public static IRetailStore Create(string databasePath)
    {
        var type = Type.GetType("Crm.Retail.Core.SqliteRetailStore, Crm.Retail.Core") ?? throw new InvalidOperationException("لم يتم العثور على SqliteRetailStore من مشروع Core");
        return (IRetailStore)(Activator.CreateInstance(type, databasePath) ?? throw new InvalidOperationException("تعذر تشغيل مخزن SQLite"));
    }
}
