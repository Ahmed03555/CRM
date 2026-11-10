using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Attachments.GetAttachments;

internal sealed class GetAttachmentsQueryHandler(IReadDbContext db, ICacheService cache)
    : IQueryHandler<GetAttachmentsQuery, List<AttachmentDto>>
{
    public async Task<Result<List<AttachmentDto>>> Handle(GetAttachmentsQuery request, CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync(
            $"attachments:{request.EntityType}:{request.EntityId}",
            ct => db.Attachments
                // Composite index (entity_type, entity_id) → index seek.
                .Where(a => a.EntityType == request.EntityType && a.EntityId == request.EntityId)
                .OrderByDescending(a => a.Id)
                .Select(a => new AttachmentDto(a.Id, a.FileName, a.ContentType, a.SizeBytes, a.Url, a.WebpUrl, a.AvifUrl,
                    a.ThumbnailUrl, a.Status, a.CreatedAtUtc))
                .ToListAsync(ct),
            TimeSpan.FromMinutes(10),
            [CacheTag.Attachments],
            cancellationToken);
}
