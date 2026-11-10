using Crm.Domain.Common;

namespace Crm.Domain.Deals;

/// <summary>
/// A product line on a deal (quote line). Name and price are SNAPSHOTS taken when the
/// line is added, so later catalog price changes never rewrite historical quotes.
/// </summary>
public sealed class DealLineItem : Entity
{
    private DealLineItem() { }

    public Guid DealId { get; private set; }
    public Guid ProductId { get; private set; }
    public string ProductName { get; private set; } = null!;
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal DiscountPercent { get; private set; }

    /// <summary>Quantity × price − discount, rounded to cents.</summary>
    public decimal Total => Math.Round(Quantity * UnitPrice * (1 - DiscountPercent / 100m), 2);

    internal static DealLineItem Create(Guid dealId, Guid productId, string productName, int quantity,
        decimal unitPrice, decimal discountPercent) => new()
    {
        DealId = dealId,
        ProductId = productId,
        ProductName = productName,
        Quantity = quantity,
        UnitPrice = unitPrice,
        DiscountPercent = Math.Clamp(discountPercent, 0, 100)
    };
}
