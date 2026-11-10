using System.Security.Cryptography;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Webhooks;

namespace Crm.Application.Features.Webhooks.CreateWebhook;

internal sealed class CreateWebhookCommandHandler(IApplicationDbContext db) : ICommandHandler<CreateWebhookCommand, CreatedWebhookDto>
{
    public async Task<Result<CreatedWebhookDto>> Handle(CreateWebhookCommand request, CancellationToken cancellationToken)
    {
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var webhook = WebhookSubscription.Create(request.Url, secret, request.Description, request.Events);

        db.WebhookSubscriptions.Add(webhook);
        await db.SaveChangesAsync(cancellationToken);
        return new CreatedWebhookDto(webhook.Id, secret);
    }
}
