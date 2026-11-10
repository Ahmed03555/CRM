using Crm.Domain.Common;

namespace Crm.Domain.Leads;

public enum LeadStatus
{
    New = 1,
    Contacted = 2,
    Qualified = 3,
    Unqualified = 4,
    Converted = 5
}

/// <summary>
/// An unqualified prospect. Once qualified it is converted into a Contact
/// (+ Company and optionally a Deal) and becomes read-only.
/// </summary>
public sealed class Lead : AuditableEntity
{
    private Lead() { }

    public string FirstName { get; private set; } = null!;
    public string LastName { get; private set; } = null!;
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public string? CompanyName { get; private set; }
    public string? JobTitle { get; private set; }
    public LeadSource Source { get; private set; }
    public LeadStatus Status { get; private set; }
    public int Score { get; private set; }
    public Guid OwnerId { get; private set; }
    public string? Notes { get; private set; }
    public Guid? ConvertedContactId { get; private set; }
    public Guid? ConvertedDealId { get; private set; }
    public DateTime? ConvertedAtUtc { get; private set; }
    public Guid? CampaignId { get; private set; }

    public static Lead Create(
        string firstName, string lastName, string? email, string? phone, string? companyName,
        string? jobTitle, LeadSource source, Guid ownerId, string? notes)
    {
        var lead = new Lead { Status = LeadStatus.New };
        lead.Apply(firstName, lastName, email, phone, companyName, jobTitle, source, ownerId, notes);
        return lead;
    }

    public Result Update(
        string firstName, string lastName, string? email, string? phone, string? companyName,
        string? jobTitle, LeadSource source, LeadStatus status, Guid ownerId, string? notes)
    {
        if (Status == LeadStatus.Converted)
        {
            return LeadErrors.AlreadyConverted;
        }

        if (status == LeadStatus.Converted)
        {
            return LeadErrors.UseConvertEndpoint;
        }

        Status = status;
        Apply(firstName, lastName, email, phone, companyName, jobTitle, source, ownerId, notes);
        return Result.Success();
    }

    public Result Convert(Guid contactId, Guid? dealId, DateTime nowUtc)
    {
        if (Status == LeadStatus.Converted)
        {
            return LeadErrors.AlreadyConverted;
        }

        if (Status == LeadStatus.Unqualified)
        {
            return LeadErrors.Unqualified;
        }

        Status = LeadStatus.Converted;
        ConvertedContactId = contactId;
        ConvertedDealId = dealId;
        ConvertedAtUtc = nowUtc;
        Raise(new LeadConvertedEvent(Id, contactId, dealId));
        return Result.Success();
    }

    /// <summary>Marketing attribution: which campaign produced this lead.</summary>
    public void AttributeToCampaign(Guid? campaignId) => CampaignId = campaignId;

    /// <summary>Re-computes the score (also run nightly in bulk by a background job).</summary>
    public void RecalculateScore() => Score = LeadScoringPolicy.Calculate(this);

    private void Apply(
        string firstName, string lastName, string? email, string? phone, string? companyName,
        string? jobTitle, LeadSource source, Guid ownerId, string? notes)
    {
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        Email = email?.Trim().ToLowerInvariant();
        Phone = phone;
        CompanyName = companyName?.Trim();
        JobTitle = jobTitle;
        Source = source;
        OwnerId = ownerId;
        Notes = notes;
        RecalculateScore();
    }
}

public sealed record LeadConvertedEvent(Guid LeadId, Guid ContactId, Guid? DealId) : IDomainEvent;

public static class LeadErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Leads.NotFound", $"Lead '{id}' was not found.");
    public static readonly Error AlreadyConverted = Error.Conflict("Leads.AlreadyConverted", "Lead has already been converted.");
    public static readonly Error Unqualified = Error.Conflict("Leads.Unqualified", "Unqualified leads cannot be converted.");
    public static readonly Error UseConvertEndpoint = Error.Validation("Leads.UseConvert", "Use the convert endpoint to convert a lead.");
}
