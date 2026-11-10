using Crm.Domain.Common;

namespace Crm.Domain.Products;

/// <summary>Catalog item that can be quoted on deals.</summary>
public sealed class Product : AuditableEntity
{
    private Product() { }

    public string Name { get; private set; } = null!;
    public string Sku { get; private set; } = null!;
    public string? Description { get; private set; }
    public decimal UnitPrice { get; private set; }
    public string Currency { get; private set; } = "USD";
    public bool IsActive { get; private set; }

    public static Product Create(string name, string sku, string? description, decimal unitPrice, string currency)
    {
        var product = new Product { IsActive = true };
        product.Update(name, sku, description, unitPrice, currency, true);
        return product;
    }

    public void Update(string name, string sku, string? description, decimal unitPrice, string currency, bool isActive)
    {
        Name = name.Trim();
        Sku = sku.Trim().ToUpperInvariant();
        Description = description;
        UnitPrice = unitPrice;
        Currency = currency.ToUpperInvariant();
        IsActive = isActive;
    }
}

public static class ProductErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Products.NotFound", $"Product '{id}' was not found.");
    public static readonly Error SkuTaken = Error.Conflict("Products.SkuTaken", "SKU is already in use.");
}
