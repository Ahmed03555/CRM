using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Contacts;
using Crm.Domain.Deals;
using Crm.Domain.Tickets;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Contacts.GetContactById;

internal sealed class GetContactByIdQueryHandler(IReadDbContext db, ICacheService cache)
    : IQueryHandler<GetContactByIdQuery, ContactDetailsDto>
{
    public async Task<Result<ContactDetailsDto>> Handle(GetContactByIdQuery request, CancellationToken cancellationToken)
    {
        var contact = await cache.GetOrCreateAsync(
            $"contacts:{request.Id}",
            ct => Load(request.Id, ct),
            TimeSpan.FromMinutes(5),
            [CacheTag.Contacts, CacheTag.Deals, CacheTag.Tickets, CacheTag.Activities],
            cancellationToken);

        return contact is null ? ContactErrors.NotFound(request.Id) : contact;
    }

    /// <summary>Header + 3 counters in ONE round-trip (correlated sub-queries, each index-backed).</summary>
    private Task<ContactDetailsDto?> Load(Guid id, CancellationToken ct) =>
        db.Contacts
            .Where(c => c.Id == id)
            .Select(c => new ContactDetailsDto(
                c.Id, c.FirstName, c.LastName, c.Email, c.Phone, c.JobTitle,
                c.CompanyId, c.Company != null ? c.Company.Name : null,
                c.OwnerId, db.Users.Where(u => u.Id == c.OwnerId).Select(u => u.FullName).FirstOrDefault(),
                c.Source, c.AvatarUrl, c.Tags,
                db.Deals.Count(d => d.ContactId == c.Id && d.Status == DealStatus.Open),
                db.Tickets.Count(t => t.ContactId == c.Id && t.Status != TicketStatus.Closed && t.Status != TicketStatus.Resolved),
                db.Activities.Count(a => a.ContactId == c.Id && a.CompletedAtUtc == null),
                c.CreatedAtUtc, c.UpdatedAtUtc))
            .FirstOrDefaultAsync(ct);
}
