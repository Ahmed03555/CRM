namespace Crm.Domain.Common;

/// <summary>Value object: two addresses with the same parts are equal.</summary>
public sealed record Address(string? Street, string? City, string? State, string? PostalCode, string? Country);
