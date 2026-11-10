namespace Crm.Application.Abstractions.Caching;

/// <summary>
/// Two-level cache (in-memory L1 + Redis L2) with stampede protection:
/// if 1,000 requests miss the same key at once, the factory runs only once.
/// Tags allow evicting a whole group (e.g. every cached "contacts" page) at once.
/// </summary>
public interface ICacheService
{
    Task<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan? expiration = null,
        IEnumerable<string>? tags = null,
        CancellationToken cancellationToken = default);

    Task RemoveAsync(string key, CancellationToken cancellationToken = default);

    Task RemoveByTagsAsync(IEnumerable<string> tags, CancellationToken cancellationToken = default);
}

/// <summary>Cache tag names — one per aggregate so invalidation is precise.</summary>
public static class CacheTag
{
    public const string Users = "users";
    public const string Teams = "teams";
    public const string Companies = "companies";
    public const string Contacts = "contacts";
    public const string Leads = "leads";
    public const string Pipelines = "pipelines";
    public const string Deals = "deals";
    public const string Activities = "activities";
    public const string Tickets = "tickets";
    public const string Products = "products";
    public const string Attachments = "attachments";
    public const string Dashboard = "dashboard";
    public const string Search = "search";
    public const string Webhooks = "webhooks";
    public const string Campaigns = "campaigns";
    public const string Notifications = "notifications";
}
