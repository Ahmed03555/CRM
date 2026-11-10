using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Webhooks.GetWebhooks;

public sealed record GetWebhooksQuery : IQuery<List<WebhookDto>>;
