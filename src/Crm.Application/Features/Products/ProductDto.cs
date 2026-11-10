namespace Crm.Application.Features.Products;

public sealed record ProductDto(Guid Id, string Name, string Sku, string? Description, decimal UnitPrice, string Currency, bool IsActive);
