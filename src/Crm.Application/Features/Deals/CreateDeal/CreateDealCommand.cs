using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Deals.CreateDeal;

public sealed record CreateDealCommand(
    string Title,
    decimal Amount,
    string Currency,
    Guid? PipelineId,
    Guid? StageId,
    Guid? CompanyId,
    Guid? ContactId,
    Guid? OwnerId,
    DateOnly? ExpectedCloseDate,
    IReadOnlyList<string>? Tags) : ICommand<Guid>, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Deals, CacheTag.Companies, CacheTag.Contacts, CacheTag.Search, CacheTag.Dashboard];
}
