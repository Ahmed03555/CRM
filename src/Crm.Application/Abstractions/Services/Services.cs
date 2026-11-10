using System.Linq.Expressions;
using Crm.Domain.Users;

namespace Crm.Application.Abstractions.Services;

/// <summary>The authenticated caller (resolved from the JWT).</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    Guid UserId { get; }
    UserRole? Role { get; }
    bool IsInRole(params UserRole[] roles);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}

public sealed record AccessToken(string Token, DateTime ExpiresAtUtc);

public interface ITokenService
{
    AccessToken CreateAccessToken(User user);
    string GenerateRefreshToken();
    string HashToken(string token);
    TimeSpan RefreshTokenLifetime { get; }
}

public sealed record StoredFile(string Path, string Url);

/// <summary>Blob storage (local disk / S3 / Azure Blob). URLs are served through the CDN.</summary>
public interface IFileStorage
{
    Task<StoredFile> SaveAsync(Stream content, string fileName, string folder, CancellationToken cancellationToken);
    Task<Stream> OpenReadAsync(string path, CancellationToken cancellationToken);
    Task DeleteAsync(string path, CancellationToken cancellationToken);
}

public sealed record ProcessedImage(byte[] Webp, byte[] Avif, byte[] Thumbnail);

/// <summary>Converts uploaded images to modern formats (WebP/AVIF) — much smaller than JPEG/PNG.</summary>
public interface IImageProcessor
{
    Task<ProcessedImage> ProcessAsync(Stream input, CancellationToken cancellationToken);
}

/// <summary>Queues slow work (emails, webhooks, image processing) to the background worker.</summary>
public interface IJobScheduler
{
    string Enqueue<TJob>(Expression<Func<TJob, Task>> job);
}

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken);
}

/// <summary>Calls an external webhook endpoint (with timeout + retries configured in Infrastructure).</summary>
public interface IWebhookSender
{
    Task SendAsync(string url, string secret, string eventName, string payloadJson, CancellationToken cancellationToken);
}
