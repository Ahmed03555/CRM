using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;

namespace Crm.Application.Features.Contacts.UpdateContact;

public sealed record UpdateContactCommand(
    Guid Id,
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    string? JobTitle,
    Guid? CompanyId,
    Guid OwnerId,
    LeadSource Source,
    IReadOnlyList<string>? Tags) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Contacts, CacheTag.Companies, CacheTag.Search];
}
