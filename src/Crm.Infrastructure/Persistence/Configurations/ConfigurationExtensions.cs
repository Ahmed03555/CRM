using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

/// <summary>Reusable mapping helpers so every table is configured the same way.</summary>
internal static class ConfigurationExtensions
{
    public const string NotDeleted = "is_deleted = false";

    /// <summary>Audit columns + PostgreSQL xmin as an optimistic-concurrency token (no extra column needed).</summary>
    public static void ConfigureAuditable<T>(this EntityTypeBuilder<T> builder) where T : AuditableEntity
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        // PostgreSQL system column xmin changes on every UPDATE → free optimistic concurrency token.
        builder.Property(e => e.Version).HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
        builder.Ignore(e => e.DomainEvents);
    }

    /// <summary>
    /// Trigram GIN index → ILIKE '%term%' becomes an index scan instead of a full table scan.
    /// It gets its OWN name so EF keeps it separate from a unique/B-tree index on the same column.
    /// </summary>
    public static IndexBuilder<T> HasTrigramIndex<T>(this EntityTypeBuilder<T> builder, System.Linq.Expressions.Expression<Func<T, object?>> column)
        where T : class
    {
        var body = column.Body is System.Linq.Expressions.UnaryExpression unary ? unary.Operand : column.Body;
        var member = ((System.Linq.Expressions.MemberExpression)body).Member.Name;

        return builder.HasIndex(column, $"IX_{typeof(T).Name}_{member}_Trgm").HasMethod("gin").HasOperators("gin_trgm_ops");
    }
}
