using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;

namespace Crm.Application.Features.Contacts.CreateContact;

public sealed record CreateContactCommand(
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    string? JobTitle,
    Guid? CompanyId,
    Guid? OwnerId,
    LeadSource Source,
    IReadOnlyList<string>? Tags) : ICommand<Guid>, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Contacts, CacheTag.Companies, CacheTag.Search, CacheTag.Dashboard];
}
