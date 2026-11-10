using System.Diagnostics;
using System.Text.Json;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Auditing;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Crm.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Runs inside SaveChanges, so EVERY write is covered without handler code:
///  * fills created/updated audit columns,
///  * turns DELETE into a soft delete,
///  * appends an AuditLog row (old → new values) in the same transaction.
/// Registered as a singleton (works with DbContext pooling); the current user is read per call.
/// </summary>
internal sealed class AuditingInterceptor(ICurrentUser currentUser, TimeProvider timeProvider) : SaveChangesInterceptor
{
    private static readonly HashSet<string> IgnoredProperties =
        [nameof(AuditableEntity.Version), nameof(AuditableEntity.UpdatedAtUtc), nameof(AuditableEntity.UpdatedById)];

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } context)
        {
            Apply(context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is { } context)
        {
            Apply(context);
        }

        return base.SavingChanges(eventData, result);
    }

    private void Apply(DbContext context)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        Guid? userId = currentUser.IsAuthenticated ? currentUser.UserId : null;
        var traceId = Activity.Current?.TraceId.ToString();
        var logs = new List<AuditLog>();

        foreach (var entry in context.ChangeTracker.Entries<AuditableEntity>())
        {
            AuditAction? action = null;

            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAtUtc = now;
                    entry.Entity.CreatedById = userId;
                    action = AuditAction.Created;
                    break;

                case EntityState.Modified:
                    entry.Entity.UpdatedAtUtc = now;
                    entry.Entity.UpdatedById = userId;
                    action = AuditAction.Updated;
                    break;

                case EntityState.Deleted:
                    // Soft delete: keep the row (history, references), hide it via the global query filter.
                    entry.State = EntityState.Modified;
                    entry.Entity.IsDeleted = true;
                    entry.Entity.DeletedAtUtc = now;
                    entry.Entity.UpdatedAtUtc = now;
                    entry.Entity.UpdatedById = userId;
                    action = AuditAction.Deleted;
                    break;
            }

            if (action is { } a)
            {
                logs.Add(AuditLog.Create(entry.Metadata.ClrType.Name, entry.Entity.Id, a, Changes(entry, a), userId, traceId, now));
            }
        }

        if (logs.Count > 0)
        {
            context.Set<AuditLog>().AddRange(logs);
        }
    }

    /// <summary>Only the CHANGED columns are stored (compact jsonb), never the whole row.</summary>
    private static string? Changes(EntityEntry entry, AuditAction action)
    {
        if (action == AuditAction.Deleted)
        {
            return null;
        }

        var diff = new Dictionary<string, object?>();
        foreach (var property in entry.Properties)
        {
            var name = property.Metadata.Name;
            if (IgnoredProperties.Contains(name) || name.Contains("Password", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (action == AuditAction.Created)
            {
                diff[name] = property.CurrentValue;
            }
            else if (property.IsModified && !Equals(property.OriginalValue, property.CurrentValue))
            {
                diff[name] = new { from = property.OriginalValue, to = property.CurrentValue };
            }
        }

        return diff.Count == 0 ? null : JsonSerializer.Serialize(diff);
    }
}
