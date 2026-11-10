using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Common;

/// <summary>Offset pagination result — for tables with page numbers.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasNextPage => Page < TotalPages;
    public bool HasPreviousPage => Page > 1;
}

/// <summary>
/// Keyset (cursor) pagination result — for infinite scroll / feeds.
/// Unlike OFFSET it stays O(log n) on page 10,000 because it seeks by index.
/// </summary>
public sealed record CursorPage<T>(IReadOnlyList<T> Items, string? NextCursor, bool HasMore);

public static class Paging
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public static (int Page, int PageSize) Normalize(int page, int pageSize) =>
        (Math.Max(page, 1), Math.Clamp(pageSize <= 0 ? DefaultPageSize : pageSize, 1, MaxPageSize));
}

public static class QueryableExtensions
{
    /// <summary>
    /// Runs COUNT + one page query. When the count is zero the second query is skipped.
    /// </summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, int page, int pageSize, CancellationToken cancellationToken)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);

        var totalCount = await query.CountAsync(cancellationToken);
        if (totalCount == 0)
        {
            return new PagedResult<T>([], page, pageSize, 0);
        }

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<T>(items, page, pageSize, totalCount);
    }

    /// <summary>Applies the filter only when <paramref name="condition"/> is true (keeps handlers flat).</summary>
    public static IQueryable<T> WhereIf<T>(this IQueryable<T> query, bool condition, Expression<Func<T, bool>> predicate) =>
        condition ? query.Where(predicate) : query;

    /// <summary>Builds a pattern for ILIKE, escaping wildcard characters typed by the user.</summary>
    public static string ToContainsPattern(this string term) =>
        $"%{term.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
}

/// <summary>
/// Keyset pagination on sequential ids. Because ids are time-ordered (see SequentialGuid), "id &lt; cursor"
/// ORDER BY id DESC gives a newest-first feed that is an index seek on the primary key —
/// constant speed no matter how deep the user scrolls (OFFSET gets slower every page).
/// </summary>
public static class CursorPaging
{
    public static Guid? Decode(string? cursor) =>
        Guid.TryParseExact(cursor, "N", out var id) ? id : null;

    public static string Encode(Guid id) => id.ToString("N");

    /// <summary>
    /// <paramref name="query"/> must already be filtered by the cursor and ordered by id DESC.
    /// Fetches one extra row to know whether another page exists (no COUNT query needed).
    /// </summary>
    public static async Task<CursorPage<T>> ToCursorPageAsync<T>(
        this IQueryable<T> query, int pageSize, Func<T, Guid> idSelector, CancellationToken cancellationToken)
    {
        pageSize = Math.Clamp(pageSize <= 0 ? Paging.DefaultPageSize : pageSize, 1, Paging.MaxPageSize);

        var rows = await query.Take(pageSize + 1).ToListAsync(cancellationToken);
        var hasMore = rows.Count > pageSize;
        if (hasMore)
        {
            rows.RemoveAt(rows.Count - 1);
        }

        var next = hasMore ? Encode(idSelector(rows[^1])) : null;
        return new CursorPage<T>(rows, next, hasMore);
    }
}

/// <summary>Escape character used by <see cref="QueryableExtensions.ToContainsPattern"/> for LIKE wildcards.</summary>
public static class Like
{
    public const string Escape = "\\";
}
