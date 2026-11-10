using Crm.Domain.Common;
using Crm.Domain.Contacts;

namespace Crm.Domain.Companies;

/// <summary>An organisation (account) we sell to or support.</summary>
public sealed class Company : AuditableEntity
{
    private Company() { }

    public string Name { get; private set; } = null!;
    public string? Domain { get; private set; }
    public string? Industry { get; private set; }
    public int? EmployeeCount { get; private set; }
    public decimal? AnnualRevenue { get; private set; }
    public string? Phone { get; private set; }
    public string? Website { get; private set; }
    public Address? Address { get; private set; }
    public Guid OwnerId { get; private set; }
    public string? LogoUrl { get; private set; }
    public List<string> Tags { get; private set; } = [];

    public ICollection<Contact> Contacts { get; private set; } = [];

    public static Company Create(
        string name, string? domain, string? industry, int? employeeCount, decimal? annualRevenue,
        string? phone, string? website, Address? address, Guid ownerId, IEnumerable<string>? tags)
    {
        var company = new Company { OwnerId = ownerId };
        company.Update(name, domain, industry, employeeCount, annualRevenue, phone, website, address, ownerId, tags);
        company.Raise(new CompanyCreatedEvent(company.Id));
        return company;
    }

    public void Update(
        string name, string? domain, string? industry, int? employeeCount, decimal? annualRevenue,
        string? phone, string? website, Address? address, Guid ownerId, IEnumerable<string>? tags)
    {
        Name = name.Trim();
        Domain = domain?.Trim().ToLowerInvariant();
        Industry = industry;
        EmployeeCount = employeeCount;
        AnnualRevenue = annualRevenue;
        Phone = phone;
        Website = website;
        Address = address;
        OwnerId = ownerId;
        Tags = Tagging.Normalize(tags);
    }

    public void SetLogo(string? url) => LogoUrl = url;
}

public sealed record CompanyCreatedEvent(Guid CompanyId) : IDomainEvent;

public static class CompanyErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Companies.NotFound", $"Company '{id}' was not found.");
    public static readonly Error DomainTaken = Error.Conflict("Companies.DomainTaken", "A company with this domain already exists.");
}
