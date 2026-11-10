using Crm.Domain.Common;

namespace Crm.Domain.Users;

/// <summary>Role-based access control. Policies in the API are built on these roles.</summary>
public enum UserRole
{
    Admin = 1,
    Manager = 2,
    SalesRep = 3,
    Support = 4
}

/// <summary>A CRM user (employee). Owns records such as contacts, deals and tickets.</summary>
public sealed class User : AuditableEntity
{
    private User() { }

    public string Email { get; private set; } = null!;
    public string FullName { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public UserRole Role { get; private set; }
    public Guid? TeamId { get; private set; }
    public Team? Team { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime? LastLoginAtUtc { get; private set; }
    public int FailedLoginCount { get; private set; }
    public DateTime? LockoutEndUtc { get; private set; }

    /// <summary>Brute-force protection: after this many wrong passwords the account is locked.</summary>
    public const int MaxFailedLogins = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    public bool IsLockedOut(DateTime nowUtc) => LockoutEndUtc is { } end && end > nowUtc;

    public static User Create(string email, string fullName, string passwordHash, UserRole role, Guid? teamId) => new()
    {
        Email = NormalizeEmail(email),
        FullName = fullName.Trim(),
        PasswordHash = passwordHash,
        Role = role,
        TeamId = teamId,
        IsActive = true
    };

    public void Update(string fullName, UserRole role, Guid? teamId, bool isActive)
    {
        FullName = fullName.Trim();
        Role = role;
        TeamId = teamId;
        IsActive = isActive;
    }

    public void ChangePassword(string passwordHash)
    {
        PasswordHash = passwordHash;
        Unlock();
    }

    public void RecordLogin(DateTime nowUtc)
    {
        LastLoginAtUtc = nowUtc;
        FailedLoginCount = 0;
        LockoutEndUtc = null;
    }

    /// <summary>Counts a wrong password; locks the account for 15 minutes on the 5th one in a row.</summary>
    public void RecordFailedLogin(DateTime nowUtc)
    {
        FailedLoginCount++;
        if (FailedLoginCount >= MaxFailedLogins)
        {
            LockoutEndUtc = nowUtc + LockoutDuration;
            FailedLoginCount = 0;
        }
    }

    /// <summary>Admin action: lift a lockout immediately.</summary>
    public void Unlock()
    {
        FailedLoginCount = 0;
        LockoutEndUtc = null;
    }

    /// <summary>Emails are stored lower-case so the unique index is case-insensitive.</summary>
    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
