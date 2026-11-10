using Crm.Domain.Activities;
using Crm.Domain.Attachments;
using Crm.Domain.Auditing;
using Crm.Domain.Contacts;
using Crm.Domain.Notifications;
using Crm.Domain.Tickets;
using Crm.Domain.Users;
using Crm.Domain.Webhooks;
using Crm.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

internal sealed class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> builder)
    {
        builder.ConfigureAuditable();
        builder.Ignore(a => a.IsCompleted);
        builder.Property(a => a.Subject).HasMaxLength(200).IsRequired();
        builder.Property(a => a.Description).HasMaxLength(4000);
        builder.Property(a => a.Type).HasConversion<short>();
        builder.Property(a => a.Priority).HasConversion<short>();

        builder.HasIndex(a => new { a.AssignedToId, a.CompletedAtUtc, a.DueAtUtc }); // "my agenda"
        // Reminder scanner touches only pending, not-yet-reminded rows → tiny partial index.
        builder.HasIndex(a => a.DueAtUtc).HasFilter("[CompletedAtUtc] IS NULL AND [ReminderSentAtUtc] IS NULL AND " + ConfigurationExtensions.NotDeleted)
            .HasDatabaseName("IX_Activities_PendingReminders");
        builder.HasIndex(a => a.ContactId);
        builder.HasIndex(a => a.CompanyId);
        builder.HasIndex(a => a.DealId);
        builder.HasIndex(a => a.LeadId);
        builder.HasIndex(a => a.TicketId);

        builder.HasOne<User>().WithMany().HasForeignKey(a => a.AssignedToId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.ConfigureAuditable();
        // Human-friendly sequential number from the TicketNumbers SEQUENCE (TCK-1000, TCK-1001, ...).
        builder.Property(t => t.Number).HasDefaultValueSql("NEXT VALUE FOR [TicketNumbers]").ValueGeneratedOnAdd();
        builder.Property(t => t.Subject).HasMaxLength(200).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(10_000);
        builder.Property(t => t.Status).HasConversion<short>();
        builder.Property(t => t.Priority).HasConversion<short>();

        builder.HasIndex(t => t.Number).IsUnique();
        builder.HasIndex(t => new { t.Status, t.Priority, t.SlaDueAtUtc }); // support queue
        builder.HasIndex(t => t.SlaDueAtUtc).HasFilter("[ResolvedAtUtc] IS NULL AND " + ConfigurationExtensions.NotDeleted)
            .HasDatabaseName("IX_Tickets_OpenSla");
        builder.HasIndex(t => t.AssigneeId);
        builder.HasIndex(t => t.ContactId);
        builder.HasIndex(t => t.CompanyId);
        builder.HasSearchIndex(t => t.Subject);

        builder.HasOne<Contact>().WithMany().HasForeignKey(t => t.ContactId).OnDelete(DeleteBehavior.ClientSetNull);
        builder.HasOne<User>().WithMany().HasForeignKey(t => t.AssigneeId).OnDelete(DeleteBehavior.ClientSetNull);
    }
}

internal sealed class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> builder)
    {
        builder.ConfigureAuditable();
        builder.Ignore(a => a.IsImage);
        builder.Property(a => a.FileName).HasMaxLength(255).IsRequired();
        builder.Property(a => a.ContentType).HasMaxLength(150).IsRequired();
        builder.Property(a => a.StoragePath).HasMaxLength(1000).IsRequired();
        builder.Property(a => a.Url).HasMaxLength(1000);
        builder.Property(a => a.WebpUrl).HasMaxLength(1000);
        builder.Property(a => a.AvifUrl).HasMaxLength(1000);
        builder.Property(a => a.ThumbnailUrl).HasMaxLength(1000);
        builder.Property(a => a.Status).HasConversion<short>();
        builder.Property(a => a.EntityType).HasConversion<short>();
        builder.HasIndex(a => new { a.EntityType, a.EntityId });
    }
}

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Ignore(n => n.DomainEvents);
        builder.Property(n => n.Title).HasMaxLength(200).IsRequired();
        builder.Property(n => n.Message).HasMaxLength(1000).IsRequired();
        builder.Property(n => n.Link).HasMaxLength(1000);

        builder.HasIndex(n => new { n.UserId, n.Id }).IsDescending(false, true); // feed (keyset)
        builder.HasIndex(n => n.UserId).HasFilter("[IsRead] = 0").HasDatabaseName("IX_Notifications_Unread");
        builder.HasOne<User>().WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class WebhookSubscriptionConfiguration : IEntityTypeConfiguration<WebhookSubscription>
{
    public void Configure(EntityTypeBuilder<WebhookSubscription> builder)
    {
        builder.ConfigureAuditable();
        builder.Property(w => w.Url).HasMaxLength(2000).IsRequired();
        builder.Property(w => w.Secret).HasMaxLength(128).IsRequired();
        builder.Property(w => w.Description).HasMaxLength(500);
        builder.HasIndex(w => w.IsActive);
    }
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Ignore(a => a.DomainEvents);
        builder.Property(a => a.EntityName).HasMaxLength(100).IsRequired();
        builder.Property(a => a.Action).HasConversion<short>();
        builder.Property(a => a.Changes); // JSON text, nvarchar(max)
        builder.Property(a => a.TraceId).HasMaxLength(64);
        builder.HasIndex(a => new { a.EntityName, a.EntityId });
        builder.HasIndex(a => a.UserId);
        builder.HasIndex(a => a.OccurredAtUtc);
    }
}

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Type).HasMaxLength(500).IsRequired();
        builder.Property(o => o.Content).IsRequired();
        builder.Property(o => o.TraceParent).HasMaxLength(128);
        // The processor only scans unprocessed rows.
        builder.HasIndex(o => o.OccurredOnUtc).HasFilter("[ProcessedOnUtc] IS NULL").HasDatabaseName("IX_Outbox_Pending");
    }
}
