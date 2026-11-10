using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Application.Jobs;
using Crm.Domain.Attachments;
using Crm.Domain.Common;

namespace Crm.Application.Features.Attachments.UploadAttachment;

/// <summary>
/// Stores the original and returns IMMEDIATELY. Converting images to WebP/AVIF is CPU heavy,
/// so it is queued to the background worker instead of blocking the request.
/// </summary>
internal sealed class UploadAttachmentCommandHandler(IApplicationDbContext db, IFileStorage storage, IJobScheduler jobs)
    : ICommandHandler<UploadAttachmentCommand, AttachmentDto>
{
    public async Task<Result<AttachmentDto>> Handle(UploadAttachmentCommand request, CancellationToken cancellationToken)
    {
        var safeName = Path.GetFileName(request.FileName);
        var folder = $"{request.EntityType.ToString().ToLowerInvariant()}/{request.EntityId:N}";
        var stored = await storage.SaveAsync(request.Content, safeName, folder, cancellationToken);

        var attachment = Attachment.Create(safeName, request.ContentType, request.SizeBytes, stored.Path, stored.Url,
            request.EntityType, request.EntityId);

        db.Attachments.Add(attachment);
        await db.SaveChangesAsync(cancellationToken);

        if (attachment.Status == AttachmentStatus.Processing)
        {
            jobs.Enqueue<ProcessAttachmentImageJob>(job => job.RunAsync(attachment.Id, CancellationToken.None));
        }

        return new AttachmentDto(attachment.Id, attachment.FileName, attachment.ContentType, attachment.SizeBytes,
            attachment.Url, null, null, null, attachment.Status, attachment.CreatedAtUtc);
    }
}
