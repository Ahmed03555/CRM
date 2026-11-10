using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Contacts.DeleteContact;

public sealed record DeleteContactCommand(Guid Id) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Contacts, CacheTag.Companies, CacheTag.Search, CacheTag.Dashboard];
}
