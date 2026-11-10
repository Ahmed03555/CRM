using Crm.Domain.Common;

namespace Crm.Domain.Activities;

public enum ActivityType
{
    Task = 1,
    Call = 2,
    Meeting = 3,
    Email = 4,
    Note = 5
}

public enum ActivityPriority
{
    Low = 1,
    Normal = 2,
    High = 3
}

/// <summary>
/// Timeline item (task, call, meeting, email, note) linked to any CRM record.
/// Powers "my agenda", record timelines and overdue reminders.
/// </summary>
public sealed class Activity : AuditableEntity
{
    private Activity() { }

    public ActivityType Type { get; private set; }
    public string Subject { get; private set; } = null!;
    public string? Description { get; private set; }
    public DateTime? DueAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public DateTime? ReminderSentAtUtc { get; private set; }
    public ActivityPriority Priority { get; private set; }
    public Guid AssignedToId { get; private set; }
    public Guid? ContactId { get; private set; }
    public Guid? CompanyId { get; private set; }
    public Guid? DealId { get; private set; }
    public Guid? LeadId { get; private set; }
    public Guid? TicketId { get; private set; }

    public bool IsCompleted => CompletedAtUtc.HasValue;

    public static Activity Create(
        ActivityType type, string subject, string? description, DateTime? dueAtUtc, ActivityPriority priority,
        Guid assignedToId, Guid? contactId, Guid? companyId, Guid? dealId, Guid? leadId, Guid? ticketId)
    {
        var activity = new Activity
        {
            ContactId = contactId,
            CompanyId = companyId,
            DealId = dealId,
            LeadId = leadId,
            TicketId = ticketId
        };
        activity.Update(type, subject, description, dueAtUtc, priority, assignedToId);
        return activity;
    }

    public void Update(ActivityType type, string subject, string? description, DateTime? dueAtUtc, ActivityPriority priority, Guid assignedToId)
    {
        // Rescheduling resets the reminder so the new due date gets one too.
        if (dueAtUtc != DueAtUtc)
        {
            ReminderSentAtUtc = null;
        }

        Type = type;
        Subject = subject.Trim();
        Description = description;
        DueAtUtc = dueAtUtc;
        Priority = priority;
        AssignedToId = assignedToId;
    }

    public Result Complete(DateTime nowUtc)
    {
        if (IsCompleted)
        {
            return ActivityErrors.AlreadyCompleted;
        }

        CompletedAtUtc = nowUtc;
        return Result.Success();
    }

    public void Reopen() => CompletedAtUtc = null;

    public void MarkReminderSent(DateTime nowUtc) => ReminderSentAtUtc = nowUtc;
}

public static class ActivityErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Activities.NotFound", $"Activity '{id}' was not found.");
    public static readonly Error AlreadyCompleted = Error.Conflict("Activities.AlreadyCompleted", "Activity is already completed.");
}
