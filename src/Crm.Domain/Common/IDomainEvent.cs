using MediatR;

namespace Crm.Domain.Common;

/// <summary>
/// Something meaningful that happened in the domain (e.g. "deal won").
/// Events are persisted to an outbox in the same transaction as the change,
/// then published asynchronously by the worker — so side effects
/// (emails, webhooks, notifications) never slow down the HTTP request.
/// </summary>
public interface IDomainEvent : INotification;
