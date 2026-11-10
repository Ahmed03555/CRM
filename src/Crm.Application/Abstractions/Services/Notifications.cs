namespace Crm.Application.Abstractions.Services;

/// <summary>Real-time push to connected browsers (SignalR with a Redis backplane in Infrastructure).</summary>
public interface IRealtimeNotifier
{
    Task PushToUserAsync(Guid userId, string method, object payload, CancellationToken cancellationToken);
}

/// <summary>Builds absolute links for e-mails / notifications and CDN URLs for files.</summary>
public interface ILinkBuilder
{
    string App(string relativePath);
}
