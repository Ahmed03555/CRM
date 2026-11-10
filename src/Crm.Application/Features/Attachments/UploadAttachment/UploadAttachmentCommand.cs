using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;

namespace Crm.Application.Features.Attachments.UploadAttachment;

public sealed record UploadAttachmentCommand(
    Stream Content,
    string FileName,
    string ContentType,
    long SizeBytes,
    RelatedEntityType EntityType,
    Guid EntityId) : ICommand<AttachmentDto>, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Attachments];
}
