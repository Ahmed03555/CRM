using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;

namespace Crm.Application.Features.Companies.CreateCompany;

public sealed record CreateCompanyCommand(
    string Name,
    string? Domain,
    string? Industry,
    int? EmployeeCount,
    decimal? AnnualRevenue,
    string? Phone,
    string? Website,
    Address? Address,
    Guid? OwnerId,
    IReadOnlyList<string>? Tags) : ICommand<Guid>, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Companies, CacheTag.Search, CacheTag.Dashboard];
}
