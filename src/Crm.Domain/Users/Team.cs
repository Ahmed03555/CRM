using Crm.Domain.Common;

namespace Crm.Domain.Users;

/// <summary>Sales / support team. Managers see their team's pipeline and reports.</summary>
public sealed class Team : AuditableEntity
{
    private Team() { }

    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public Guid? ManagerId { get; private set; }

    public static Team Create(string name, string? description, Guid? managerId) => new()
    {
        Name = name.Trim(),
        Description = description,
        ManagerId = managerId
    };

    public void Update(string name, string? description, Guid? managerId)
    {
        Name = name.Trim();
        Description = description;
        ManagerId = managerId;
    }
}
