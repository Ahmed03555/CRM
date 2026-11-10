using Crm.Application.Abstractions.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Crm.Infrastructure.Realtime;

/// <summary>
/// WebSocket hub for live notifications. SignalR groups users by their "sub" claim
/// (Clients.User), and the Redis backplane delivers messages across every API instance —
/// even when the message is produced by the background worker.
/// </summary>
[Authorize]
public sealed class NotificationsHub : Hub
{
    public const string Path = "/hubs/notifications";
}

internal sealed class SignalRRealtimeNotifier(IHubContext<NotificationsHub> hub) : IRealtimeNotifier
{
    public Task PushToUserAsync(Guid userId, string method, object payload, CancellationToken cancellationToken) =>
        hub.Clients.User(userId.ToString()).SendAsync(method, payload, cancellationToken);
}

/// <summary>Maps SignalR's user id to the JWT "sub" claim.</summary>
internal sealed class SubClaimUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) =>
        connection.User.FindFirst("sub")?.Value
        ?? connection.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
}

internal sealed class LinkBuilder(Microsoft.Extensions.Options.IOptions<AppOptions> options) : ILinkBuilder
{
    public string App(string relativePath) => $"{options.Value.PublicUrl.TrimEnd('/')}/{relativePath.TrimStart('/')}";
}

public sealed class AppOptions
{
    public const string Section = "App";

    public string PublicUrl { get; init; } = "http://localhost:3000";
}
