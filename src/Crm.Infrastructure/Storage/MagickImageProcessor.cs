using Crm.Application.Abstractions.Services;
using ImageMagick;

namespace Crm.Infrastructure.Storage;

/// <summary>
/// Encodes uploads to AVIF + WebP and a 320px WebP thumbnail. Large originals are
/// down-scaled to 2048px first (nobody needs a 6000px avatar), and EXIF metadata is stripped
/// (smaller files + no GPS/camera data leaks).
/// </summary>
internal sealed class MagickImageProcessor : IImageProcessor
{
    private const uint MaxDimension = 2048;
    private const uint ThumbnailWidth = 320;

    public Task<ProcessedImage> ProcessAsync(Stream input, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            using var image = new MagickImage(input);
            image.AutoOrient();
            image.Strip();

            if (image.Width > MaxDimension || image.Height > MaxDimension)
            {
                image.Resize(new MagickGeometry(MaxDimension, MaxDimension) { Greater = true });
            }

            cancellationToken.ThrowIfCancellationRequested();
            var webp = Encode(image, MagickFormat.WebP, 80);
            var avif = Encode(image, MagickFormat.Avif, 60);

            using var thumb = image.Clone();
            thumb.Thumbnail(new MagickGeometry(ThumbnailWidth, 0));
            var thumbnail = Encode(thumb, MagickFormat.WebP, 75);

            return new ProcessedImage(webp, avif, thumbnail);
        }, cancellationToken);

    private static byte[] Encode(IMagickImage<byte> image, MagickFormat format, uint quality)
    {
        using var copy = image.Clone();
        copy.Quality = quality;
        return copy.ToByteArray(format);
    }
}
