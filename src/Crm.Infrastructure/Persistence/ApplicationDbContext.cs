using Crm.Application.Abstractions.Data;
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
using Crm.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Crm.Infrastructure.Persistence;

/// <summary>
/// WRITE model (change tracking on). Pooled (AddDbContextPool) so the per-request cost of
/// creating a context is near zero. Auditing, soft delete and the outbox are applied by
/// interceptors, keeping this class small.
/// </summary>
public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : DbContext(options), IApplicationDbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<Pipeline> Pipelines => Set<Pipeline>();
    public DbSet<PipelineStage> PipelineStages => Set<PipelineStage>();
    public DbSet<Deal> Deals => Set<Deal>();
    public DbSet<DealLineItem> DealLineItems => Set<DealLineItem>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<WebhookSubscription> WebhookSubscriptions => Set<WebhookSubscription>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public async Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default)
    {
        // With EnableRetryOnFailure the whole unit (incl. the transaction) must be retriable.
        var strategy = Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await Database.BeginTransactionAsync(ct);
            var result = await operation(ct);
            await transaction.CommitAsync(ct);
            return result;
        }, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) => CrmModel.Build(modelBuilder);
}

/// <summary>
/// READ model: no change tracking (≈ 2x faster materialisation, less memory), registered with
/// a POOLED FACTORY and pointed at the read-replica connection string. Handlers only see
/// IQueryable, so they naturally project to DTOs (SELECT only the needed columns).
/// </summary>
public sealed class ReadDbContext(DbContextOptions<ReadDbContext> options) : DbContext(options), IReadDbContext
{
    IQueryable<User> IReadDbContext.Users => Set<User>();
    IQueryable<Team> IReadDbContext.Teams => Set<Team>();
    IQueryable<Company> IReadDbContext.Companies => Set<Company>();
    IQueryable<Contact> IReadDbContext.Contacts => Set<Contact>();
    IQueryable<Lead> IReadDbContext.Leads => Set<Lead>();
    IQueryable<Pipeline> IReadDbContext.Pipelines => Set<Pipeline>();
    IQueryable<PipelineStage> IReadDbContext.PipelineStages => Set<PipelineStage>();
    IQueryable<Deal> IReadDbContext.Deals => Set<Deal>();
    IQueryable<DealLineItem> IReadDbContext.DealLineItems => Set<DealLineItem>();
    IQueryable<Campaign> IReadDbContext.Campaigns => Set<Campaign>();
    IQueryable<Activity> IReadDbContext.Activities => Set<Activity>();
    IQueryable<Ticket> IReadDbContext.Tickets => Set<Ticket>();
    IQueryable<Product> IReadDbContext.Products => Set<Product>();
    IQueryable<Attachment> IReadDbContext.Attachments => Set<Attachment>();
    IQueryable<Notification> IReadDbContext.Notifications => Set<Notification>();
    IQueryable<WebhookSubscription> IReadDbContext.WebhookSubscriptions => Set<WebhookSubscription>();
    IQueryable<AuditLog> IReadDbContext.AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => CrmModel.Build(modelBuilder);
}

internal sealed class ReadDbContextFactory(IDbContextFactory<ReadDbContext> factory) : IReadDbContextFactory
{
    public IReadDbContext Create() => factory.CreateDbContext();
}

/// <summary>Single source of truth for the relational model (used by both contexts).</summary>
internal static class CrmModel
{
    public static void Build(ModelBuilder modelBuilder)
    {
        // Human-friendly ticket numbers (TCK-1000, TCK-1001, ...) come from a database SEQUENCE:
        // gap-tolerant, no locking, safe under concurrent inserts from many API instances.
        modelBuilder.HasSequence<long>("TicketNumbers").StartsAt(1000).IncrementsBy(1);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CrmModel).Assembly);
        modelBuilder.ApplySoftDeleteFilters();
        modelBuilder.UseConsistentTableNames();
    }
}
