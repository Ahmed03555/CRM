using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Notifications.MarkNotificationsRead;

/// <summary>Marks the given notifications as read, or ALL of the user's notifications when <paramref name="Ids"/> is empty.</summary>
public sealed record MarkNotificationsReadCommand(IReadOnlyList<Guid>? Ids) : ICommand<int>;
