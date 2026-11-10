using Crm.Application.Abstractions.Data;
using Crm.Application.Common.Notifications;
using Crm.Domain.Companies;
using Crm.Domain.Contacts;
using Crm.Domain.Deals;
using Crm.Domain.Leads;
using Crm.Domain.Tickets;
using Crm.Domain.Webhooks;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Events;

/*
 * Side effects of domain events. These handlers run in the BACKGROUND WORKER
 * (events are stored in the outbox in the same transaction as the change and
 * published asynchronously), so HTTP requests never wait for e-mails/webhooks
 * and no event is lost if the process crashes.
 */

internal sealed class CompanyCreatedHandler(WebhookDispatcher webhooks) : INotificationHandler<CompanyCreatedEvent>
{
    public Task Handle(CompanyCreatedEvent e, CancellationToken ct) => webhooks.DispatchAsync(WebhookEvents.CompanyCreated, e, ct);
}

internal sealed class ContactCreatedHandler(WebhookDispatcher webhooks) : INotificationHandler<ContactCreatedEvent>
{
    public Task Handle(ContactCreatedEvent e, CancellationToken ct) => webhooks.DispatchAsync(WebhookEvents.ContactCreated, e, ct);
}

internal sealed class LeadConvertedHandler(WebhookDispatcher webhooks) : INotificationHandler<LeadConvertedEvent>
{
    public Task Handle(LeadConvertedEvent e, CancellationToken ct) => webhooks.DispatchAsync(WebhookEvents.LeadConverted, e, ct);
}

internal sealed class DealStageChangedHandler(WebhookDispatcher webhooks) : INotificationHandler<DealStageChangedEvent>
{
    public Task Handle(DealStageChangedEvent e, CancellationToken ct) => webhooks.DispatchAsync(WebhookEvents.DealStageChanged, e, ct);
}

internal sealed class DealWonHandler(WebhookDispatcher webhooks, NotificationDispatcher notifier, IReadDbContext db)
    : INotificationHandler<DealWonEvent>
{
    public async Task Handle(DealWonEvent e, CancellationToken ct)
    {
        var title = await db.Deals.Where(d => d.Id == e.DealId).Select(d => d.Title).FirstOrDefaultAsync(ct);
        await notifier.NotifyAsync(e.OwnerId, "Deal won 🎉", $"{title} — {e.Currency} {e.Amount:N2}", $"/deals/{e.DealId}", cancellationToken: ct);
        await webhooks.DispatchAsync(WebhookEvents.DealWon, e, ct);
    }
}

internal sealed class DealLostHandler(WebhookDispatcher webhooks) : INotificationHandler<DealLostEvent>
{
    public Task Handle(DealLostEvent e, CancellationToken ct) => webhooks.DispatchAsync(WebhookEvents.DealLost, e, ct);
}

internal sealed class TicketCreatedHandler(WebhookDispatcher webhooks) : INotificationHandler<TicketCreatedEvent>
{
    public Task Handle(TicketCreatedEvent e, CancellationToken ct) => webhooks.DispatchAsync(WebhookEvents.TicketCreated, e, ct);
}

internal sealed class TicketAssignedHandler(WebhookDispatcher webhooks, NotificationDispatcher notifier, IReadDbContext db)
    : INotificationHandler<TicketAssignedEvent>
{
    public async Task Handle(TicketAssignedEvent e, CancellationToken ct)
    {
        // Ticket + assignee e-mail in ONE query.
        var info = await db.Tickets
            .Where(t => t.Id == e.TicketId)
            .Select(t => new
            {
                t.Number,
                t.Subject,
                Email = db.Users.Where(u => u.Id == e.AssigneeId).Select(u => u.Email).FirstOrDefault()
            })
            .FirstOrDefaultAsync(ct);

        if (info is not null)
        {
            await notifier.NotifyAsync(e.AssigneeId, $"Ticket TCK-{info.Number} assigned to you", info.Subject,
                $"/tickets/{e.TicketId}", info.Email, ct);
        }

        await webhooks.DispatchAsync(WebhookEvents.TicketAssigned, e, ct);
    }
}
