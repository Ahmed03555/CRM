using Crm.Domain.Common;

namespace Crm.Application.Features.Companies;

/// <summary>Lightweight row for list screens — only the columns the grid shows.</summary>
public sealed record CompanyListItemDto(
    Guid Id,
    string Name,
    string? Domain,
    string? Industry,
    int? EmployeeCount,
    Guid OwnerId,
    string? OwnerName,
    int ContactCount,
    string? LogoUrl,
    List<string> Tags,
    DateTime CreatedAtUtc);

/// <summary>Full record for the details page, including aggregated deal figures.</summary>
public sealed record CompanyDetailsDto(
    Guid Id,
    string Name,
    string? Domain,
    string? Industry,
    int? EmployeeCount,
    decimal? AnnualRevenue,
    string? Phone,
    string? Website,
    Address? Address,
    Guid OwnerId,
    string? OwnerName,
    string? LogoUrl,
    List<string> Tags,
    int ContactCount,
    int OpenDealCount,
    decimal OpenDealAmount,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);
