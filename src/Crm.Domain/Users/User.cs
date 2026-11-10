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

    public void ChangePassword(string passwordHash) => PasswordHash = passwordHash;

    public void RecordLogin(DateTime nowUtc) => LastLoginAtUtc = nowUtc;

    /// <summary>Emails are stored lower-case so the unique index is case-insensitive.</summary>
    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
