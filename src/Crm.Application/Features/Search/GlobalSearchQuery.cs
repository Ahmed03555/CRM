using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Search;

/// <summary>
/// Autocomplete for the global search box. The front-end DEBOUNCES keystrokes (300 ms)
/// and calls this endpoint; each entity type returns at most <paramref name="Limit"/> hits.
/// </summary>
public sealed record GlobalSearchQuery(string Term, int Limit = 5) : IQuery<GlobalSearchResultDto>;

public sealed record SearchHitDto(Guid Id, string Type, string Title, string? Subtitle, string Url);

public sealed record GlobalSearchResultDto(string Term, List<SearchHitDto> Hits);
