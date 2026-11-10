using Crm.Domain.Common;

namespace Crm.Domain.Campaigns;

public enum CampaignType
{
    Email = 1,
    Event = 2,
    Webinar = 3,
    Advertisement = 4,
    SocialMedia = 5,
    Referral = 6
}

public enum CampaignStatus
{
    Planned = 1,
    Active = 2,
    Completed = 3,
    Cancelled = 4
}

/// <summary>
/// Marketing campaign. Leads are attributed to campaigns, which lets marketing
/// measure cost-per-lead and ROI (won revenue vs. actual cost).
/// </summary>
public sealed class Campaign : AuditableEntity
{
    private Campaign() { }

    public string Name { get; private set; } = null!;
    public CampaignType Type { get; private set; }
    public CampaignStatus Status { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }
    public decimal Budget { get; private set; }
    public decimal ActualCost { get; private set; }
    public decimal ExpectedRevenue { get; private set; }
    public Guid OwnerId { get; private set; }
    public string? Description { get; private set; }

    public static Result<Campaign> Create(string name, CampaignType type, DateOnly startDate, DateOnly? endDate,
        decimal budget, decimal expectedRevenue, Guid ownerId, string? description)
    {
        var campaign = new Campaign { Status = CampaignStatus.Planned };
        var result = campaign.Update(name, type, startDate, endDate, budget, campaign.ActualCost, expectedRevenue, ownerId, description);
        return result.IsSuccess ? campaign : result.Error;
    }

    public Result Update(string name, CampaignType type, DateOnly startDate, DateOnly? endDate, decimal budget,
        decimal actualCost, decimal expectedRevenue, Guid ownerId, string? description)
    {
        if (endDate is { } end && end < startDate)
        {
            return CampaignErrors.InvalidDates;
        }

        Name = name.Trim();
        Type = type;
        StartDate = startDate;
        EndDate = endDate;
        Budget = budget;
        ActualCost = actualCost;
        ExpectedRevenue = expectedRevenue;
        OwnerId = ownerId;
        Description = description;
        return Result.Success();
    }

    public Result ChangeStatus(CampaignStatus status)
    {
        if (Status is CampaignStatus.Completed or CampaignStatus.Cancelled && status == CampaignStatus.Active)
        {
            return CampaignErrors.AlreadyFinished;
        }

        Status = status;
        return Result.Success();
    }
}

public static class CampaignErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Campaigns.NotFound", $"Campaign '{id}' was not found.");
    public static readonly Error InvalidDates = Error.Validation("Campaigns.InvalidDates", "End date must be on or after the start date.");
    public static readonly Error AlreadyFinished = Error.Conflict("Campaigns.Finished", "A finished campaign cannot be re-activated.");
}
