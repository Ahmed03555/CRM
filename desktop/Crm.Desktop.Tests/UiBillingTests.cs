using Crm.Desktop;
using Crm.Retail.Core;
using Xunit;

namespace Crm.Desktop.Tests;

public sealed class UiBillingTests
{
    [Fact]
    public void NumericParserRejectsCurrencyTextInsteadOfReturningZero()
    {
        Assert.False(UiBilling.TryParseDecimal("85.00 ج.م", out _));
        Assert.True(UiBilling.TryParseDecimal("85.00", out var value));
        Assert.Equal(85m, value);
    }

    [Fact]
    public void AddingRealStockProductAndEstimatingCartIncludesDiscountAndTax()
    {
        var product = new Product("p", "قهوة", "100", "مشروبات", 100, 50, 4, TaxPercent: 14);
        var cart = new List<CartDraftLine>();
        UiBilling.AddOrIncrement(cart, product);
        UiBilling.AddOrIncrement(cart, product);
        var estimate = UiBilling.Estimate(cart.Select(x => x with { DiscountPercent = 10 }));
        Assert.Single(cart);
        Assert.Equal(2m, cart[0].Quantity);
        Assert.Equal(200m, estimate.Subtotal);
        Assert.Equal(20m, estimate.Discount);
        Assert.Equal(25.2m, estimate.Tax);
        Assert.Equal(205.2m, estimate.Total);
    }

    [Fact]
    public void FractionalStockIsClampedAndRoundingMatchesServerAwayFromZero()
    {
        var product = new Product("p", "وزن", "100", "عام", 0.01m, 0, 0.5m);
        var cart = new List<CartDraftLine>();
        UiBilling.AddOrIncrement(cart, product);
        UiBilling.AddOrIncrement(cart, product);
        Assert.Equal(0.5m, Assert.Single(cart).Quantity);
        Assert.Equal(0.01m, UiBilling.Estimate(cart).Total);
    }

    [Fact]
    public void InvoiceHtmlContainsEscapedExactFinancialAndStatusFields()
    {
        var invoice = new Invoice("i", "INV-1", "b", "c", "عميل <مهم>", DateTimeOffset.Parse("2026-01-02T03:04:05Z"), new List<InvoiceLine>
        {
            new("p", "قهوة & شاي", 2, 100, 10, 14, 200, 20, 25.2m, 205.2m)
        }, 200, 20, 25.2m, 205.2m, 50, 155.2m, "بطاقة", "ملاحظة <خاصة>", true);
        var html = UiBilling.BuildInvoiceHtml(invoice, new BusinessSettings("متجر <النخبة>", "العنوان", "010", "TAX-1", "ج.م"));
        Assert.Contains("متجر &lt;النخبة&gt;", html);
        Assert.Contains("الرقم الضريبي: TAX-1", html);
        Assert.Contains("المجموع الفرعي", html);
        Assert.Contains("الخصم", html);
        Assert.Contains("الضريبة", html);
        Assert.Contains("بطاقة", html);
        Assert.Contains("مرتجعة", html);
        Assert.Contains("قهوة &amp; شاي", html);
        Assert.Contains("window.print()", html);
        Assert.Contains("@media print", html);
        Assert.Contains("الفرع: b", html);
    }
}
