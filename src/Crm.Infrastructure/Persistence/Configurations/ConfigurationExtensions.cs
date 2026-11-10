using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

/// <summary>Reusable mapping helpers so every table is configured the same way.</summary>
internal static class ConfigurationExtensions
{
    public const string NotDeleted = "[IsDeleted] = 0";

    /// <summary>Audit columns + a SQL Server rowversion as the optimistic-concurrency token.</summary>
    public static void ConfigureAuditable<T>(this EntityTypeBuilder<T> builder) where T : AuditableEntity
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        // rowversion is bumped by SQL Server on every UPDATE → a stale edit fails instead of overwriting.
        builder.Property(e => e.Version).IsRowVersion().HasConversion<byte[]>();
        builder.Ignore(e => e.DomainEvents);
    }

    /// <summary>
    /// Narrow nonclustered index on a searched text column. LIKE '%term%' cannot SEEK, but scanning
    /// this small index is far cheaper than scanning the whole clustered table (wide rows).
    /// Named explicitly so EF keeps it separate from any unique index on the same column.
    /// </summary>
    public static IndexBuilder<T> HasSearchIndex<T>(this EntityTypeBuilder<T> builder, System.Linq.Expressions.Expression<Func<T, object?>> column)
        where T : class
    {
        var body = column.Body is System.Linq.Expressions.UnaryExpression unary ? unary.Operand : column.Body;
        var member = ((System.Linq.Expressions.MemberExpression)body).Member.Name;

        return builder.HasIndex(column, $"IX_{typeof(T).Name}_{member}_Search");
    }
}
