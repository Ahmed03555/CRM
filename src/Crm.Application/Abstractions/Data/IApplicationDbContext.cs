using Crm.Domain.Activities;
using Crm.Domain.Attachments;
using Crm.Domain.Auditing;
using Crm.Domain.Campaigns;
using Crm.Domain.Companies;
using Crm.Domain.Contacts;
using Crm.Domain.Deals;
using Crm.Domain.Leads;
using Crm.Domain.Notifications;
using Crm.Domain.Pipelines;
using Crm.Domain.Products;
using Crm.Domain.Tickets;
using Crm.Domain.Users;
using Crm.Domain.Webhooks;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Abstractions.Data;

/// <summary>
/// WRITE side of CQRS: change-tracked context used only by command handlers.
/// Audit columns, audit logs and the outbox are handled by interceptors on save.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<User> Users { get; }
    DbSet<Team> Teams { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Company> Companies { get; }
    DbSet<Contact> Contacts { get; }
    DbSet<Lead> Leads { get; }
    DbSet<Pipeline> Pipelines { get; }
    DbSet<PipelineStage> PipelineStages { get; }
    DbSet<Deal> Deals { get; }
    DbSet<DealLineItem> DealLineItems { get; }
    DbSet<Campaign> Campaigns { get; }
    DbSet<Activity> Activities { get; }
    DbSet<Ticket> Tickets { get; }
    DbSet<Product> Products { get; }
    DbSet<Attachment> Attachments { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<WebhookSubscription> WebhookSubscriptions { get; }
    DbSet<AuditLog> AuditLogs { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Wraps several SaveChanges calls in ONE database transaction (e.g. lead conversion).</summary>
    Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default);
}

/// <summary>
/// READ side of CQRS: no change tracking (less memory, faster materialisation)
/// and may be wired to a read-replica connection string.
/// Exposes IQueryable only, so handlers are pushed towards projections (Select)
/// that fetch exactly the columns they need.
/// </summary>
public interface IReadDbContext : IAsyncDisposable
{
    IQueryable<User> Users { get; }
    IQueryable<Team> Teams { get; }
    IQueryable<Company> Companies { get; }
    IQueryable<Contact> Contacts { get; }
    IQueryable<Lead> Leads { get; }
    IQueryable<Pipeline> Pipelines { get; }
    IQueryable<PipelineStage> PipelineStages { get; }
    IQueryable<Deal> Deals { get; }
    IQueryable<DealLineItem> DealLineItems { get; }
    IQueryable<Campaign> Campaigns { get; }
    IQueryable<Activity> Activities { get; }
    IQueryable<Ticket> Tickets { get; }
    IQueryable<Product> Products { get; }
    IQueryable<Attachment> Attachments { get; }
    IQueryable<Notification> Notifications { get; }
    IQueryable<WebhookSubscription> WebhookSubscriptions { get; }
    IQueryable<AuditLog> AuditLogs { get; }
}

/// <summary>
/// Creates independent read contexts (from a pool) so independent queries can run
/// IN PARALLEL — a single DbContext is not thread-safe.
/// </summary>
public interface IReadDbContextFactory
{
    IReadDbContext Create();
}
