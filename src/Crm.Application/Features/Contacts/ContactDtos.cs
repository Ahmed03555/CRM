using Crm.Domain.Common;

namespace Crm.Application.Features.Contacts;

/// <summary>Grid row: only the columns the list shows (company + owner names joined in SQL).</summary>
public sealed record ContactListItemDto(
    Guid Id,
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    string? JobTitle,
    Guid? CompanyId,
    string? CompanyName,
    Guid OwnerId,
    string? OwnerName,
    string? AvatarUrl,
    List<string> Tags,
    DateTime CreatedAtUtc);

public sealed record ContactDetailsDto(
    Guid Id,
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    string? JobTitle,
    Guid? CompanyId,
    string? CompanyName,
    Guid OwnerId,
    string? OwnerName,
    LeadSource Source,
    string? AvatarUrl,
    List<string> Tags,
    int OpenDealCount,
    int OpenTicketCount,
    int PendingActivityCount,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);
