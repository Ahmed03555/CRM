using System.Linq.Expressions;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Infrastructure.Persistence;

/// <summary>Model-wide conventions shared by the write and the read DbContext.</summary>
internal static class ModelConventions
{
    /// <summary>
    /// Every query automatically excludes soft-deleted rows (WHERE [IsDeleted] = 0).
    /// Filtered indexes below are declared with the same predicate so they match.
    /// </summary>
    public static void ApplySoftDeleteFilters(this ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(t => typeof(ISoftDeletable).IsAssignableFrom(t.ClrType) && t.BaseType is null))
        {
            var parameter = Expression.Parameter(entityType.ClrType, "e");
            var body = Expression.Not(Expression.Property(parameter, nameof(ISoftDeletable.IsDeleted)));
            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(Expression.Lambda(body, parameter));
        }
    }

    /// <summary>
    /// Table name derived from the CLR type (Company → Companies), NOT from DbSet property names,
    /// so the write context (which has DbSets) and the read context (which has none) always map
    /// to the very same tables.
    /// </summary>
    public static void UseConsistentTableNames(this ModelBuilder modelBuilder)
    {
        foreach (var entity in modelBuilder.Model.GetEntityTypes().Where(e => !e.IsOwned()))
        {
            entity.SetTableName(Pluralize(entity.ClrType.Name));
        }
    }

    internal static string Pluralize(string name) =>
        name.EndsWith('y') && name.Length > 1 && !"aeiou".Contains(name[^2]) ? name[..^1] + "ies"
        : name.EndsWith('s') ? name + "es"
        : name + "s";
}
