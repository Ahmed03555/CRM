using Crm.Domain.Common;
using Crm.Domain.Leads;

namespace Crm.Application.Features.Leads;

public sealed record LeadListItemDto(
    Guid Id,
    string FirstName,
    string LastName,
    string? Email,
    string? CompanyName,
    LeadSource Source,
    LeadStatus Status,
    int Score,
    Guid OwnerId,
    string? OwnerName,
    DateTime CreatedAtUtc);

public sealed record LeadDetailsDto(
    Guid Id,
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    string? CompanyName,
    string? JobTitle,
    LeadSource Source,
    LeadStatus Status,
    int Score,
    Guid OwnerId,
    string? OwnerName,
    string? Notes,
    Guid? CampaignId,
    string? CampaignName,
    Guid? ConvertedContactId,
    Guid? ConvertedDealId,
    DateTime? ConvertedAtUtc,
    DateTime CreatedAtUtc);

public sealed record ConvertLeadResult(Guid ContactId, Guid? CompanyId, Guid? DealId);
