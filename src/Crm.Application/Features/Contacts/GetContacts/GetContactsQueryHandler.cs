using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Common;
using Crm.Domain.Common;
using Crm.Domain.Contacts;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Contacts.GetContacts;

internal sealed class GetContactsQueryHandler(IReadDbContext db, ICacheService cache)
    : IQueryHandler<GetContactsQuery, PagedResult<ContactListItemDto>>
{
    public async Task<Result<PagedResult<ContactListItemDto>>> Handle(GetContactsQuery request, CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync(
            $"contacts:list:{request}",
            ct => Load(request, ct),
            TimeSpan.FromMinutes(2),
            [CacheTag.Contacts],
            cancellationToken);

    private Task<PagedResult<ContactListItemDto>> Load(GetContactsQuery request, CancellationToken ct)
    {
        var hasSearch = !string.IsNullOrWhiteSpace(request.Search);
        var pattern = hasSearch ? request.Search!.ToContainsPattern() : string.Empty;
        var tag = request.Tag?.Trim().ToLowerInvariant();

        var query = db.Contacts
            // Trigram GIN indexes make these ILIKE '%x%' searches index-backed.
            .WhereIf(hasSearch, c =>
                EF.Functions.Like(c.FirstName + " " + c.LastName, pattern, Like.Escape) ||
                (c.Email != null && EF.Functions.Like(c.Email, pattern, Like.Escape)) ||
                (c.Phone != null && EF.Functions.Like(c.Phone, pattern, Like.Escape)))
            .WhereIf(request.CompanyId.HasValue, c => c.CompanyId == request.CompanyId)
            .WhereIf(request.OwnerId.HasValue, c => c.OwnerId == request.OwnerId)
            .WhereIf(!string.IsNullOrEmpty(tag), c => c.Tags.Contains(tag!));

        return Sort(query, request.SortBy, request.SortDescending)
            // Projection = SELECT only the needed columns; company/owner names come from
            // LEFT JOIN / correlated sub-query in the SAME statement (no N+1).
            .Select(c => new ContactListItemDto(
                c.Id, c.FirstName, c.LastName, c.Email, c.Phone, c.JobTitle,
                c.CompanyId, c.Company != null ? c.Company.Name : null,
                c.OwnerId, db.Users.Where(u => u.Id == c.OwnerId).Select(u => u.FullName).FirstOrDefault(),
                c.AvatarUrl, c.Tags, c.CreatedAtUtc))
            .ToPagedResultAsync(request.Page, request.PageSize, ct);
    }

    private static IQueryable<Contact> Sort(IQueryable<Contact> query, string? sortBy, bool descending) =>
        (sortBy?.ToLowerInvariant(), descending) switch
        {
            ("createdat", false) => query.OrderBy(c => c.CreatedAtUtc).ThenBy(c => c.Id),
            ("createdat", true) => query.OrderByDescending(c => c.CreatedAtUtc).ThenBy(c => c.Id),
            ("company", false) => query.OrderBy(c => c.Company!.Name).ThenBy(c => c.Id),
            ("company", true) => query.OrderByDescending(c => c.Company!.Name).ThenBy(c => c.Id),
            (_, true) => query.OrderByDescending(c => c.LastName).ThenByDescending(c => c.FirstName).ThenBy(c => c.Id),
            _ => query.OrderBy(c => c.LastName).ThenBy(c => c.FirstName).ThenBy(c => c.Id)
        };
}
