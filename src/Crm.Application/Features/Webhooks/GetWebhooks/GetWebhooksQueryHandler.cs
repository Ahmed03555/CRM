using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Webhooks.GetWebhooks;

internal sealed class GetWebhooksQueryHandler(IReadDbContext db) : IQueryHandler<GetWebhooksQuery, List<WebhookDto>>
{
    public async Task<Result<List<WebhookDto>>> Handle(GetWebhooksQuery request, CancellationToken cancellationToken) =>
        await db.WebhookSubscriptions
            .OrderBy(w => w.Url)
            .Select(w => new WebhookDto(w.Id, w.Url, w.Description, w.Events, w.IsActive, w.CreatedAtUtc))
            .ToListAsync(cancellationToken);
}
