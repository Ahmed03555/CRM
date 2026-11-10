using Crm.Domain.Campaigns;
using Crm.Domain.Common;
using Crm.Domain.Leads;
using Crm.Domain.Tickets;

namespace Crm.UnitTests.Domain;

public sealed class LeadTests
{
    private static Lead NewLead(LeadSource source = LeadSource.Referral, string? title = "CEO") =>
        Lead.Create("Ahmed", "Yasser", "AHMED@Example.com ", "+20100", "Acme", title, source, Guid.NewGuid(), null);

    [Fact]
    public void Score_rewards_complete_senior_referred_leads()
    {
        var lead = NewLead();
        // email 15 + phone 10 + company 15 + senior title 25 + referral 25
        lead.Score.ShouldBe(90);
        lead.Email.ShouldBe("ahmed@example.com");
    }

    [Fact]
    public void Score_is_clamped_between_0_and_100()
    {
        var lead = Lead.Create("A", "B", null, null, null, null, LeadSource.Unknown, Guid.NewGuid(), null);
        lead.Score.ShouldBe(0);
    }

    [Fact]
    public void Convert_marks_lead_and_raises_event_once()
    {
        var lead = NewLead();
        var contactId = Guid.NewGuid();

        lead.Convert(contactId, null, DateTime.UtcNow).IsSuccess.ShouldBeTrue();
        lead.Status.ShouldBe(LeadStatus.Converted);
        lead.DomainEvents.OfType<LeadConvertedEvent>().Single().ContactId.ShouldBe(contactId);

        lead.Convert(contactId, null, DateTime.UtcNow).Error.ShouldBe(LeadErrors.AlreadyConverted);
    }

    [Fact]
    public void Unqualified_lead_cannot_be_converted()
    {
        var lead = NewLead();
        lead.Update("A", "B", null, "1", null, null, LeadSource.Website, LeadStatus.Unqualified, lead.OwnerId, null);

        lead.Convert(Guid.NewGuid(), null, DateTime.UtcNow).Error.ShouldBe(LeadErrors.Unqualified);
    }
}

public sealed class TicketTests
{
    private static readonly DateTime Now = new(2026, 3, 1, 8, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(TicketPriority.Urgent, 4)]
    [InlineData(TicketPriority.High, 24)]
    [InlineData(TicketPriority.Medium, 72)]
    [InlineData(TicketPriority.Low, 168)]
    public void Sla_due_date_depends_on_priority(TicketPriority priority, int hours)
    {
        var ticket = Ticket.Create("Login broken", null, priority, null, null, null, Now);
        ticket.SlaDueAtUtc.ShouldBe(Now.AddHours(hours));
    }

    [Fact]
    public void First_response_is_recorded_when_leaving_open()
    {
        var ticket = Ticket.Create("Help", null, TicketPriority.High, null, null, null, Now);

        ticket.ChangeStatus(TicketStatus.InProgress, Now.AddHours(1));

        ticket.FirstResponseAtUtc.ShouldBe(Now.AddHours(1));
        ticket.IsSlaBreached(Now.AddHours(25)).ShouldBeTrue();
    }

    [Fact]
    public void Closed_ticket_can_only_be_reopened()
    {
        var ticket = Ticket.Create("Help", null, TicketPriority.Low, null, null, null, Now);
        ticket.ChangeStatus(TicketStatus.Closed, Now);

        ticket.ChangeStatus(TicketStatus.InProgress, Now).Error.ShouldBe(TicketErrors.Closed);
        ticket.ChangeStatus(TicketStatus.Open, Now).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Assign_raises_event_only_on_change()
    {
        var assignee = Guid.NewGuid();
        var ticket = Ticket.Create("Help", null, TicketPriority.Low, null, null, assignee, Now);
        ticket.ClearDomainEvents();

        ticket.Assign(assignee);

        ticket.DomainEvents.ShouldBeEmpty();
    }
}

public sealed class CampaignTests
{
    [Fact]
    public void End_date_before_start_is_invalid()
    {
        var result = Campaign.Create("Launch", CampaignType.Event, new DateOnly(2026, 5, 10), new DateOnly(2026, 5, 1), 1000, 5000, Guid.NewGuid(), null);
        result.Error.ShouldBe(CampaignErrors.InvalidDates);
    }

    [Fact]
    public void Finished_campaign_cannot_be_reactivated()
    {
        var campaign = Campaign.Create("Launch", CampaignType.Email, new DateOnly(2026, 5, 1), null, 0, 0, Guid.NewGuid(), null).Value;
        campaign.ChangeStatus(CampaignStatus.Completed);

        campaign.ChangeStatus(CampaignStatus.Active).Error.ShouldBe(CampaignErrors.AlreadyFinished);
    }
}

public sealed class ResultTests
{
    [Fact]
    public void Value_of_failure_throws()
    {
        Result<int> result = Error.NotFound("x", "y");
        Should.Throw<InvalidOperationException>(() => _ = result.Value);
    }

    [Fact]
    public void Implicit_conversions_work()
    {
        Result<string> ok = "hello";
        ok.IsSuccess.ShouldBeTrue();
        ok.Value.ShouldBe("hello");
    }
}

public sealed class UserLockoutTests
{
    private static readonly DateTime Now = new(2026, 6, 1, 9, 0, 0, DateTimeKind.Utc);

    private static Crm.Domain.Users.User NewUser() =>
        Crm.Domain.Users.User.Create("a@b.com", "A B", "hash", Crm.Domain.Users.UserRole.SalesRep, null);

    [Fact]
    public void Fifth_wrong_password_locks_the_account_for_15_minutes()
    {
        var user = NewUser();

        for (var i = 0; i < 4; i++) user.RecordFailedLogin(Now);
        user.IsLockedOut(Now).ShouldBeFalse();

        user.RecordFailedLogin(Now);
        user.IsLockedOut(Now).ShouldBeTrue();
        user.IsLockedOut(Now.AddMinutes(15).AddSeconds(1)).ShouldBeFalse();
    }

    [Fact]
    public void Successful_login_resets_the_counter()
    {
        var user = NewUser();
        for (var i = 0; i < 4; i++) user.RecordFailedLogin(Now);

        user.RecordLogin(Now);
        user.RecordFailedLogin(Now);

        user.FailedLoginCount.ShouldBe(1);
        user.IsLockedOut(Now).ShouldBeFalse();
    }

    [Fact]
    public void Unlock_and_password_change_lift_the_lockout()
    {
        var user = NewUser();
        for (var i = 0; i < 5; i++) user.RecordFailedLogin(Now);

        user.Unlock();
        user.IsLockedOut(Now).ShouldBeFalse();

        for (var i = 0; i < 5; i++) user.RecordFailedLogin(Now);
        user.ChangePassword("new-hash");
        user.IsLockedOut(Now).ShouldBeFalse();
    }
}
