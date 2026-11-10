using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Services;
using Crm.Domain.Attachments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Crm.Application.Jobs;

/// <summary>
/// Background job: converts an uploaded image to AVIF + WebP (+ a 320px WebP thumbnail).
/// AVIF is typically ~50% smaller than JPEG and WebP ~30% smaller, so pages load faster
/// and CDN bandwidth drops. Runs in the worker so uploads never wait for encoding.
/// </summary>
public sealed class ProcessAttachmentImageJob(
    IApplicationDbContext db,
    IFileStorage storage,
    IImageProcessor images,
    ICacheService cache,
    ILogger<ProcessAttachmentImageJob> logger)
{
    public async Task RunAsync(Guid attachmentId, CancellationToken cancellationToken)
    {
        var attachment = await db.Attachments.SingleOrDefaultAsync(a => a.Id == attachmentId, cancellationToken);
        if (attachment is null || attachment.Status != AttachmentStatus.Processing)
        {
            return;
        }

        try
        {
            await using var original = await storage.OpenReadAsync(attachment.StoragePath, cancellationToken);
            var processed = await images.ProcessAsync(original, cancellationToken);

            var folder = Path.GetDirectoryName(attachment.StoragePath)?.Replace('\\', '/') ?? "images";
            var baseName = Path.GetFileNameWithoutExtension(attachment.FileName);

            // The three uploads are independent → run them in parallel.
            var uploads = await Task.WhenAll(
                Save(processed.Avif, $"{baseName}.avif", folder, cancellationToken),
                Save(processed.Webp, $"{baseName}.webp", folder, cancellationToken),
                Save(processed.Thumbnail, $"{baseName}.thumb.webp", folder, cancellationToken));

            attachment.MarkImageReady(uploads[1].Url, uploads[0].Url, uploads[2].Url);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Image processing failed for attachment {AttachmentId}", attachmentId);
            attachment.MarkFailed();
        }

        await db.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagsAsync([CacheTag.Attachments], cancellationToken);
    }

    private async Task<StoredFile> Save(byte[] bytes, string name, string folder, CancellationToken ct)
    {
        await using var stream = new MemoryStream(bytes, writable: false);
        return await storage.SaveAsync(stream, name, folder, ct);
    }
}
