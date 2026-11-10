using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Webhooks.CreateWebhook;

public sealed record CreateWebhookCommand(string Url, string? Description, IReadOnlyList<string> Events)
    : ICommand<CreatedWebhookDto>, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Webhooks];
}
