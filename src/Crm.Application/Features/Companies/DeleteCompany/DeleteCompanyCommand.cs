using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Companies.DeleteCompany;

/// <summary>Soft delete — the row stays for audit/history but disappears from every query.</summary>
public sealed record DeleteCompanyCommand(Guid Id) : ICommand, ICacheInvalidator
{
    public IEnumerable<string> CacheTags => [CacheTag.Companies, CacheTag.Contacts, CacheTag.Search, CacheTag.Dashboard];
}
