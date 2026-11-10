using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;

namespace Crm.Application.Features.Companies.UpdateCompany;

public sealed record UpdateCompanyCommand(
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
    IReadOnlyList<string>? Tags) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Companies, CacheTag.Contacts, CacheTag.Search, CacheTag.Dashboard];
}
