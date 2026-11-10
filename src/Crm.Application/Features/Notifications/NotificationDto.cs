namespace Crm.Application.Features.Notifications;

public sealed record NotificationDto(Guid Id, string Title, string Message, string? Link, bool IsRead, DateTime CreatedAtUtc);

public sealed record NotificationFeedDto(int UnreadCount, Common.CursorPage<NotificationDto> Page);
