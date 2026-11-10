using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Attachments;
using Crm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Attachments.DeleteAttachment;

/// <summary>Soft delete only — the blob is kept for the retention period (compliance).</summary>
internal sealed class DeleteAttachmentCommandHandler(IApplicationDbContext db) : ICommandHandler<DeleteAttachmentCommand>
{
    public async Task<Result> Handle(DeleteAttachmentCommand request, CancellationToken cancellationToken)
    {
        var attachment = await db.Attachments.SingleOrDefaultAsync(a => a.Id == request.Id, cancellationToken);
        if (attachment is null)
        {
            return AttachmentErrors.NotFound(request.Id);
        }

        db.Attachments.Remove(attachment);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
