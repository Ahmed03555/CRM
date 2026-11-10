using Crm.Domain.Common;
using Crm.Domain.Companies;

namespace Crm.Domain.Contacts;

/// <summary>A person we interact with, optionally linked to a company.</summary>
public sealed class Contact : AuditableEntity
{
    private Contact() { }

    public string FirstName { get; private set; } = null!;
    public string LastName { get; private set; } = null!;
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public string? JobTitle { get; private set; }
    public Guid? CompanyId { get; private set; }
    public Company? Company { get; private set; }
    public Guid OwnerId { get; private set; }
    public LeadSource Source { get; private set; }
    public string? AvatarUrl { get; private set; }
    public List<string> Tags { get; private set; } = [];

    public string FullName => $"{FirstName} {LastName}";

    public static Contact Create(
        string firstName, string lastName, string? email, string? phone, string? jobTitle,
        Guid? companyId, Guid ownerId, LeadSource source, IEnumerable<string>? tags)
    {
        var contact = new Contact();
        contact.Update(firstName, lastName, email, phone, jobTitle, companyId, ownerId, source, tags);
        contact.Raise(new ContactCreatedEvent(contact.Id));
        return contact;
    }

    public void Update(
        string firstName, string lastName, string? email, string? phone, string? jobTitle,
        Guid? companyId, Guid ownerId, LeadSource source, IEnumerable<string>? tags)
    {
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        Email = email?.Trim().ToLowerInvariant();
        Phone = phone;
        JobTitle = jobTitle;
        CompanyId = companyId;
        OwnerId = ownerId;
        Source = source;
        Tags = Tagging.Normalize(tags);
    }

    public void SetAvatar(string? url) => AvatarUrl = url;
}

public sealed record ContactCreatedEvent(Guid ContactId) : IDomainEvent;

public static class ContactErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Contacts.NotFound", $"Contact '{id}' was not found.");
    public static readonly Error EmailTaken = Error.Conflict("Contacts.EmailTaken", "A contact with this email already exists.");
}
