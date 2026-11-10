namespace Crm.Domain.Common;

/// <summary>Where a lead / contact originally came from (used for marketing attribution).</summary>
public enum LeadSource
{
    Unknown = 0,
    Website = 1,
    Referral = 2,
    SocialMedia = 3,
    Email = 4,
    ColdCall = 5,
    Event = 6,
    Partner = 7,
    Advertisement = 8
}

/// <summary>Entity types that can own attachments / be referenced generically.</summary>
public enum RelatedEntityType
{
    Contact = 1,
    Company = 2,
    Deal = 3,
    Lead = 4,
    Ticket = 5
}
