using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Application.Common;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Notifications.GetNotifications;

internal sealed class GetNotificationsQueryHandler(IReadDbContextFactory factory, ICurrentUser currentUser)
    : IQueryHandler<GetNotificationsQuery, NotificationFeedDto>
{
    public async Task<Result<NotificationFeedDto>> Handle(GetNotificationsQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var cursor = CursorPaging.Decode(request.Cursor);

        // Unread badge + feed page are independent → run both queries in parallel
        // on separate pooled contexts; the request takes max(a, b) instead of a + b.
        var countTask = CountUnreadAsync(userId, cancellationToken);
        var pageTask = LoadPageAsync(userId, cursor, request, cancellationToken);
        await Task.WhenAll(countTask, pageTask);

        return new NotificationFeedDto(countTask.Result, pageTask.Result);
    }

    private async Task<int> CountUnreadAsync(Guid userId, CancellationToken ct)
    {
        await using var db = factory.Create();
        // Partial index "WHERE is_read = false" keeps this count tiny and fast.
        return await db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead, ct);
    }

    private async Task<CursorPage<NotificationDto>> LoadPageAsync(Guid userId, Guid? cursor, GetNotificationsQuery request, CancellationToken ct)
    {
        await using var db = factory.Create();
        return await db.Notifications
            .Where(n => n.UserId == userId)
            .WhereIf(request.UnreadOnly, n => !n.IsRead)
            .WhereIf(cursor.HasValue, n => n.Id.CompareTo(cursor!.Value) < 0)
            .OrderByDescending(n => n.Id)
            .Select(n => new NotificationDto(n.Id, n.Title, n.Message, n.Link, n.IsRead, n.CreatedAtUtc))
            .ToCursorPageAsync(request.PageSize, n => n.Id, ct);
    }
}
