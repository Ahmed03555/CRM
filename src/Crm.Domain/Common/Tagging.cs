namespace Crm.Domain.Common;

/// <summary>Tags are stored as a JSON array column — normalised (trimmed, lower-case, unique) once here.</summary>
public static class Tagging
{
    public const int MaxTags = 20;

    public static List<string> Normalize(IEnumerable<string>? tags) =>
        tags is null
            ? []
            : tags.Where(t => !string.IsNullOrWhiteSpace(t))
                  .Select(t => t.Trim().ToLowerInvariant())
                  .Distinct()
                  .Take(MaxTags)
                  .ToList();
}
