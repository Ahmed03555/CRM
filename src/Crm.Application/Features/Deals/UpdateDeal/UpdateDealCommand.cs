using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Deals.UpdateDeal;

/// <summary><paramref name="Version"/> enables optimistic concurrency: a stale edit returns 409 instead of overwriting.</summary>
public sealed record UpdateDealCommand(
    Guid Id,
    string Title,
    decimal Amount,
    string Currency,
    Guid? CompanyId,
    Guid? ContactId,
    Guid OwnerId,
    DateOnly? ExpectedCloseDate,
    IReadOnlyList<string>? Tags,
    ulong? Version) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Deals, CacheTag.Companies, CacheTag.Contacts, CacheTag.Search, CacheTag.Dashboard];
}
