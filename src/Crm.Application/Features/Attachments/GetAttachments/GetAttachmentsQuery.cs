using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;

namespace Crm.Application.Features.Attachments.GetAttachments;

public sealed record GetAttachmentsQuery(RelatedEntityType EntityType, Guid EntityId) : IQuery<List<AttachmentDto>>;
