using Crm.Domain.Campaigns;

namespace Crm.Application.Features.Campaigns;

/// <summary>Campaign with its marketing KPIs computed in SQL.</summary>
public sealed record CampaignDto(
    Guid Id,
    string Name,
    CampaignType Type,
    CampaignStatus Status,
    DateOnly StartDate,
    DateOnly? EndDate,
    decimal Budget,
    decimal ActualCost,
    decimal ExpectedRevenue,
    Guid OwnerId,
    int LeadCount,
    int ConvertedLeadCount,
    decimal WonRevenue,
    decimal? CostPerLead,
    decimal? RoiPercent);
