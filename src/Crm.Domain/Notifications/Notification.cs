using Crm.Domain.Common;

namespace Crm.Domain.Notifications;

/// <summary>In-app notification shown in the user's bell menu.</summary>
public sealed class Notification : Entity
{
    private Notification() { }

    public Guid UserId { get; private set; }
    public string Title { get; private set; } = null!;
    public string Message { get; private set; } = null!;
    public string? Link { get; private set; }
    public bool IsRead { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? ReadAtUtc { get; private set; }

    public static Notification Create(Guid userId, string title, string message, string? link, DateTime nowUtc) => new()
    {
        UserId = userId,
        Title = title,
        Message = message,
        Link = link,
        CreatedAtUtc = nowUtc
    };

    public void MarkRead(DateTime nowUtc)
    {
        if (IsRead) return;
        IsRead = true;
        ReadAtUtc = nowUtc;
    }
}
