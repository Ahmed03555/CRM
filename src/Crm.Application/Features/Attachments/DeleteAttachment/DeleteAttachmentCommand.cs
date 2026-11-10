using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Attachments.DeleteAttachment;

public sealed record DeleteAttachmentCommand(Guid Id) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Attachments];
}
