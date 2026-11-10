using Crm.Domain.Common;

namespace Crm.Domain.Webhooks;

/// <summary>
/// External system subscribed to CRM events (e.g. "deal.won"). Payloads are signed
/// with HMAC-SHA256 using <see cref="Secret"/> so receivers can verify authenticity.
/// </summary>
public sealed class WebhookSubscription : AuditableEntity
{
    public const string AllEvents = "*";

    private WebhookSubscription() { }

    public string Url { get; private set; } = null!;
    public string Secret { get; private set; } = null!;
    public string? Description { get; private set; }
    public List<string> Events { get; private set; } = [];
    public bool IsActive { get; private set; }

    public static WebhookSubscription Create(string url, string secret, string? description, IEnumerable<string> events) => new()
    {
        Url = url,
        Secret = secret,
        Description = description,
        Events = events.Select(e => e.Trim().ToLowerInvariant()).Distinct().ToList(),
        IsActive = true
    };

    public bool IsSubscribedTo(string eventName) =>
        IsActive && (Events.Contains(AllEvents) || Events.Contains(eventName));

    public void Deactivate() => IsActive = false;
}

/// <summary>Event names published to webhooks (stable public contract).</summary>
public static class WebhookEvents
{
    public const string CompanyCreated = "company.created";
    public const string ContactCreated = "contact.created";
    public const string LeadConverted = "lead.converted";
    public const string DealStageChanged = "deal.stage_changed";
    public const string DealWon = "deal.won";
    public const string DealLost = "deal.lost";
    public const string TicketCreated = "ticket.created";
    public const string TicketAssigned = "ticket.assigned";

    public static readonly string[] All =
    [
        CompanyCreated, ContactCreated, LeadConverted, DealStageChanged, DealWon, DealLost, TicketCreated, TicketAssigned
    ];
}

public static class WebhookErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Webhooks.NotFound", $"Webhook '{id}' was not found.");
}
