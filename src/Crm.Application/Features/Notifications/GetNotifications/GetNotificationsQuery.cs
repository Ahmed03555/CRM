using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;

namespace Crm.Application.Features.Notifications.GetNotifications;

public sealed record GetNotificationsQuery(string? Cursor = null, int PageSize = Paging.DefaultPageSize, bool UnreadOnly = false)
    : IQuery<NotificationFeedDto>;
