using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Notifications.MarkNotificationsRead;

internal sealed class MarkNotificationsReadCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : ICommandHandler<MarkNotificationsReadCommand, int>
{
    /// <summary>Set-based UPDATE: marking 500 notifications read is ONE statement, not 500 round-trips.</summary>
    public async Task<Result<int>> Handle(MarkNotificationsReadCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var userId = currentUser.UserId;
        var ids = request.Ids ?? [];

        var updated = await db.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .Where(n => ids.Count == 0 || ids.Contains(n.Id))
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.IsRead, true)
                .SetProperty(n => n.ReadAtUtc, now), cancellationToken);

        return updated;
    }
}
