using Crm.Domain.Common;

namespace Crm.Domain.Attachments;

public enum AttachmentStatus
{
    Processing = 1,
    Ready = 2,
    Failed = 3
}

/// <summary>
/// File attached to a CRM record. Images are converted to WebP + AVIF (and a
/// small WebP thumbnail) by a background job, so uploads return instantly.
/// </summary>
public sealed class Attachment : AuditableEntity
{
    private Attachment() { }

    public string FileName { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long SizeBytes { get; private set; }
    public string StoragePath { get; private set; } = null!;
    public string? Url { get; private set; }
    public string? WebpUrl { get; private set; }
    public string? AvifUrl { get; private set; }
    public string? ThumbnailUrl { get; private set; }
    public AttachmentStatus Status { get; private set; }
    public RelatedEntityType EntityType { get; private set; }
    public Guid EntityId { get; private set; }

    public bool IsImage => ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);

    public static Attachment Create(string fileName, string contentType, long sizeBytes, string storagePath,
        string url, RelatedEntityType entityType, Guid entityId)
    {
        var isImage = contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);
        return new Attachment
        {
            FileName = fileName,
            ContentType = contentType,
            SizeBytes = sizeBytes,
            StoragePath = storagePath,
            Url = url,
            EntityType = entityType,
            EntityId = entityId,
            Status = isImage ? AttachmentStatus.Processing : AttachmentStatus.Ready
        };
    }

    public void MarkImageReady(string webpUrl, string avifUrl, string thumbnailUrl)
    {
        WebpUrl = webpUrl;
        AvifUrl = avifUrl;
        ThumbnailUrl = thumbnailUrl;
        Status = AttachmentStatus.Ready;
    }

    public void MarkFailed() => Status = AttachmentStatus.Failed;
}

public static class AttachmentErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Attachments.NotFound", $"Attachment '{id}' was not found.");
    public static readonly Error TooLarge = Error.Validation("Attachments.TooLarge", "File exceeds the maximum allowed size.");
    public static readonly Error UnsupportedType = Error.Validation("Attachments.UnsupportedType", "File type is not allowed.");
}
