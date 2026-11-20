using System.Globalization;
using System.Net;
using System.Text;
using Crm.Retail.Core;

namespace Crm.Desktop;

public sealed record CartDraftLine(Product Product, decimal Quantity, decimal DiscountPercent = 0);

public readonly record struct CartEstimate(decimal Subtotal, decimal Discount, decimal Tax, decimal Total);

public static class UiBilling
{
    public static bool TryParseDecimal(string? value, out decimal result)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            result = 0;
            return false;
        }

        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out result)
            || decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out result);
    }

    public static bool TryParseNonNegative(string? value, out decimal result)
        => TryParseDecimal(value, out result) && result >= 0;

    public static void AddOrIncrement(ICollection<CartDraftLine> lines, Product product)
    {
        if (product.Stock <= 0) return;
        var existing = lines.FirstOrDefault(x => x.Product.Id == product.Id);
        if (existing is null)
        {
            lines.Add(new CartDraftLine(product, Math.Min(1m, product.Stock)));
            return;
        }

        var replacement = existing with { Quantity = Math.Min(product.Stock, existing.Quantity + 1) };
        var list = lines.ToList();
        var index = list.IndexOf(existing);
        list[index] = replacement;
        lines.Clear();
        foreach (var line in list) lines.Add(line);
    }

    public static CartEstimate Estimate(IEnumerable<CartDraftLine> lines)
    {
        decimal subtotal = 0;
        decimal discount = 0;
        decimal tax = 0;
        foreach (var line in lines)
        {
            var lineSubtotal = decimal.Round(line.Product.SalePrice * line.Quantity, 2, MidpointRounding.AwayFromZero);
            var lineDiscount = decimal.Round(lineSubtotal * Math.Clamp(line.DiscountPercent, 0, 100) / 100m, 2, MidpointRounding.AwayFromZero);
            var lineTax = decimal.Round((lineSubtotal - lineDiscount) * line.Product.TaxPercent / 100m, 2, MidpointRounding.AwayFromZero);
            subtotal += lineSubtotal;
            discount += lineDiscount;
            tax += lineTax;
        }

        return new CartEstimate(decimal.Round(subtotal, 2, MidpointRounding.AwayFromZero), decimal.Round(discount, 2, MidpointRounding.AwayFromZero), decimal.Round(tax, 2, MidpointRounding.AwayFromZero), decimal.Round(subtotal - discount + tax, 2, MidpointRounding.AwayFromZero));
    }

    public static string BuildInvoiceHtml(Invoice invoice, BusinessSettings business, string? branchName = null)
    {
        static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
        static string N(decimal value) => value.ToString("N2", CultureInfo.InvariantCulture);
        var lines = string.Join("", invoice.Lines.Select(line => $"<tr><td>{E(line.Description)}</td><td>{N(line.Quantity)}</td><td>{N(line.UnitPrice)}</td><td>{N(line.DiscountPercent)}%</td><td>{N(line.TaxPercent)}%</td><td>{N(line.Total)} {E(business.Currency)}</td></tr>"));
        var returned = invoice.Returned ? "مرتجعة" : "سارية";
        var date = invoice.CreatedAt.LocalDateTime.ToString("g", CultureInfo.CurrentCulture);
        var branch = $"<p>الفرع: {E(branchName ?? invoice.BranchId)}</p>";
        var html = $"<!doctype html><html lang='ar' dir='rtl'><head><meta charset='utf-8'><title>{E(invoice.Number)}</title><style>body{{font-family:'Noto Sans Arabic',sans-serif;color:#161512;max-width:820px;margin:40px auto;padding:20px}}h1{{font-size:26px;border-bottom:2px solid #995900;padding-bottom:12px}}table{{width:100%;border-collapse:collapse;margin-top:24px}}td,th{{padding:10px;border-bottom:1px solid #e2e0db;text-align:right}}.totals{{margin-top:24px;width:340px;margin-right:auto}}.totals div{{display:flex;justify-content:space-between;padding:5px}}.print-button{{background:#995900;color:#fff;border:0;border-radius:6px;padding:10px 18px;font-weight:600;cursor:pointer}}@media print{{body{{margin:0;max-width:none}}.print-button{{display:none}}}}</style></head><body><button class='print-button' onclick='window.print()'>طباعة / حفظ PDF</button><h1>{E(business.Name)}</h1><p>{E(business.Address)} · {E(business.Phone)}<br>الرقم الضريبي: {E(business.TaxNumber)}</p><p>الفاتورة: {E(invoice.Number)}<br>التاريخ: {E(date)}<br>العميل: {E(invoice.CustomerName)}<br>طريقة الدفع: {E(invoice.PaymentMethod)}<br>الحالة: {E(returned)}</p><table><thead><tr><th>الصنف</th><th>الكمية</th><th>السعر</th><th>الخصم</th><th>الضريبة</th><th>الإجمالي</th></tr></thead><tbody>{lines}</tbody></table><div class='totals'><div><span>المجموع الفرعي</span><span>{N(invoice.Subtotal)} {E(business.Currency)}</span></div><div><span>الخصم</span><span>{N(invoice.Discount)} {E(business.Currency)}</span></div><div><span>الضريبة</span><span>{N(invoice.Tax)} {E(business.Currency)}</span></div><div><b>الإجمالي</b><b>{N(invoice.Total)} {E(business.Currency)}</b></div><div><span>المدفوع</span><span>{N(invoice.Paid)} {E(business.Currency)}</span></div><div><span>الرصيد</span><span>{N(invoice.Balance)} {E(business.Currency)}</span></div></div><p>ملاحظات: {E(invoice.Notes)}</p></body></html>";
        return html.Replace("<table><thead>", branch + "<table><thead>", StringComparison.Ordinal);
    }
}
