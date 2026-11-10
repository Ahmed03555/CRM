namespace Crm.Application.Features.Webhooks;

public sealed record WebhookDto(Guid Id, string Url, string? Description, List<string> Events, bool IsActive, DateTime CreatedAtUtc);

/// <summary>The secret is returned ONCE at creation so the receiver can verify signatures.</summary>
public sealed record CreatedWebhookDto(Guid Id, string Secret);
