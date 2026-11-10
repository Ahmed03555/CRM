using Crm.Domain.Attachments;

namespace Crm.Application.Features.Attachments;

/// <summary>
/// The UI renders &lt;picture&gt; with AVIF → WebP → original fallbacks and lazy-loads the thumbnail.
/// </summary>
public sealed record AttachmentDto(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    string? Url,
    string? WebpUrl,
    string? AvifUrl,
    string? ThumbnailUrl,
    AttachmentStatus Status,
    DateTime CreatedAtUtc);
