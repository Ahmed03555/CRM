using Crm.Retail.Core;
using Xunit;

namespace Crm.Retail.Tests;

public sealed class RetailStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "crm-retail-tests", Guid.NewGuid().ToString("N"));
    private readonly string _database;

    public RetailStoreTests()
    {
        Directory.CreateDirectory(_directory);
        _database = Path.Combine(_directory, "retail.db");
    }

    public void Dispose()
    {
        try { Directory.Delete(_directory, true); } catch { }
    }

    [Fact]
    public void MoneyAndTaxesAreRoundedAwayFromZeroOnServer()
    {
        var store = BasicStore(stock: 5, salePrice: 100, tax: 14);
        var invoice = store.CreateInvoice(new InvoiceRequest("money-1", "branch", null, new() { new("product", 1.5m, 10) }, 0), "tester");
        Assert.Equal(150m, invoice.Subtotal);
        Assert.Equal(15m, invoice.Discount);
        Assert.Equal(18.9m, invoice.Tax);
        Assert.Equal(153.9m, invoice.Total);
        Assert.Equal(153.9m, invoice.Lines.Single().Total);
    }

    [Fact]
    public void DuplicateSaleLinesAggregateTheirStockQuantity()
    {
        var store = BasicStore(stock: 10);
        var invoice = store.CreateInvoice(new InvoiceRequest("duplicate-1", "branch", null, new() { new("product", 2), new("product", 3) }, 0), "tester");
        Assert.Single(invoice.Lines);
        Assert.Equal(5m, invoice.Lines[0].Quantity);
        Assert.Equal(5m, store.GetSnapshot().Products.Single().Stock);
    }

    [Fact]
    public void InsufficientStockRollsBackInvoiceAndStockAtomically()
    {
        var store = BasicStore(stock: 2);
        Assert.Throws<RetailValidationException>(() => store.CreateInvoice(new InvoiceRequest("short-1", "branch", null, new() { new("product", 3) }, 0), "tester"));
        var snapshot = store.GetSnapshot();
        Assert.Equal(2m, snapshot.Products.Single().Stock);
        Assert.Empty(snapshot.Invoices);
    }

    [Fact]
    public void SaleRequestIsIdempotentAcrossStoreInstances()
    {
        var first = BasicStore(stock: 3);
        var second = new SqliteRetailStore(_database);
        var request = new InvoiceRequest("same-request", "branch", null, new() { new("product", 1) }, 0);
        var original = first.CreateInvoice(request, "first");
        var replay = second.CreateInvoice(request, "second");
        Assert.Equal(original.Id, replay.Id);
        Assert.Single(second.GetSnapshot().Invoices);
        Assert.Equal(2m, second.GetSnapshot().Products.Single().Stock);
    }

    [Fact]
    public void ChangedPayloadWithExistingRequestIdIsRejected()
    {
        var store = BasicStore(stock: 5);
        store.CreateInvoice(new InvoiceRequest("conflict", "branch", null, new() { new("product", 1) }, 0), "tester");
        Assert.Throws<RetailValidationException>(() => store.CreateInvoice(new InvoiceRequest("conflict", "branch", null, new() { new("product", 2) }, 0), "tester"));
        Assert.Equal(4m, store.GetSnapshot().Products.Single().Stock);
    }

    [Fact]
    public async Task ConcurrentSalesCannotOversellSharedStock()
    {
        var first = BasicStore(stock: 1);
        var second = new SqliteRetailStore(_database);
        var requests = new[] { new InvoiceRequest("concurrent-a", "branch", null, new() { new("product", 1) }, 0), new InvoiceRequest("concurrent-b", "branch", null, new() { new("product", 1) }, 0) };
        var results = await Task.WhenAll(requests.Select((request, index) => Task.Run(() => TryCreate(index == 0 ? first : second, request))));
        Assert.Equal(1, results.Count(x => x));
        Assert.Equal(0m, first.GetSnapshot().Products.Single().Stock);
        Assert.Single(first.GetSnapshot().Invoices);
    }

    [Fact]
    public void ReturnRestoresStockOnlyOnce()
    {
        var store = BasicStore(stock: 3);
        var invoice = store.CreateInvoice(new InvoiceRequest("return-1", "branch", null, new() { new("product", 2) }, 0), "tester");
        var returned = store.ReturnInvoice(invoice.Id, "tester");
        Assert.True(returned.Returned);
        Assert.Equal(3m, store.GetSnapshot().Products.Single().Stock);
        Assert.Throws<RetailValidationException>(() => store.ReturnInvoice(invoice.Id, "tester"));
    }

    [Fact]
    public void OverpaymentAndPaymentOnReturnedInvoiceAreRejected()
    {
        var store = BasicStore(stock: 3, salePrice: 100, tax: 0);
        Assert.Throws<RetailValidationException>(() => store.CreateInvoice(new InvoiceRequest("over-create", "branch", null, new() { new("product", 1) }, 101), "tester"));
        var invoice = store.CreateInvoice(new InvoiceRequest("payment-1", "branch", null, new() { new("product", 1) }, 20), "tester");
        Assert.Throws<RetailValidationException>(() => store.AddPayment(new PaymentRequest(invoice.Id, 81), "tester"));
        store.ReturnInvoice(invoice.Id, "tester");
        Assert.Throws<RetailValidationException>(() => store.AddPayment(new PaymentRequest(invoice.Id, 1), "tester"));
    }

    [Fact]
    public void NegativePaidIsRejectedBeforeRoundingWithoutChangingStock()
    {
        var store = BasicStore(stock: 3);
        store.SaveSupplier(new Supplier("supplier", "مورد"), "tester");
        Assert.Throws<RetailValidationException>(() => store.CreateInvoice(new InvoiceRequest("negative-sale", "branch", null, new() { new("product", 1) }, -0.001m), "tester"));
        Assert.Throws<RetailValidationException>(() => store.CreatePurchase(new PurchaseRequest("negative-purchase", "branch", "supplier", new() { new("product", 2, 10) }, -1m), "tester"));
        Assert.Empty(store.GetSnapshot().Invoices);
        Assert.Empty(store.GetSnapshot().Purchases);
        Assert.Equal(3m, store.GetSnapshot().Products.Single().Stock);
    }

    [Fact]
    public void PurchaseRequiresSupplierAndUpdatesStockAndCostAtomically()
    {
        var store = BasicStore(stock: 1, costPrice: 20);
        store.SaveSupplier(new Supplier("supplier", "مورد الاختبار", "+201001234567"), "tester");
        var purchase = store.CreatePurchase(new PurchaseRequest("purchase-1", "branch", "supplier", new() { new("product", 4, 35) }, 0), "tester");
        Assert.Equal(4m, purchase.Lines.Single().Quantity);
        var product = store.GetSnapshot().Products.Single();
        Assert.Equal(5m, product.Stock);
        Assert.Equal(35m, product.CostPrice);
        Assert.Throws<RetailValidationException>(() => store.CreatePurchase(new PurchaseRequest("purchase-bad", "branch", "missing", new() { new("product", 1, 1) }, 0), "tester"));
    }

    [Fact]
    public void ExistingProductCannotEditStockThroughSaveProduct()
    {
        var store = BasicStore(stock: 8);
        var product = store.GetSnapshot().Products.Single();
        Assert.Throws<RetailValidationException>(() => store.SaveProduct(product with { Stock = 99 }, "tester"));
        store.AdjustStock(new StockAdjustment("product", -3, "تالف"), "tester");
        Assert.Equal(5m, store.GetSnapshot().Products.Single().Stock);
    }

    [Fact]
    public void BackupCanBeOpenedByAnotherStore()
    {
        var store = BasicStore(stock: 4);
        store.CreateInvoice(new InvoiceRequest("backup-sale", "branch", null, new() { new("product", 1) }, 0), "tester");
        var backup = Path.Combine(_directory, "backup.db");
        store.Backup(backup);
        var restored = new SqliteRetailStore(backup);
        Assert.Single(restored.GetSnapshot().Invoices);
        Assert.Equal(3m, restored.GetSnapshot().Products.Single().Stock);
    }

    [Fact]
    public void PurchaseRequestIsIdempotentAcrossInstances()
    {
        var first = BasicStore(stock: 0);
        first.SaveSupplier(new Supplier("supplier", "مورد", "+201001234567"), "tester");
        var second = new SqliteRetailStore(_database);
        var request = new PurchaseRequest("purchase-replay", "branch", "supplier", new() { new("product", 2, 12) }, 0);
        var original = first.CreatePurchase(request, "first");
        var replay = second.CreatePurchase(request, "second");
        Assert.Equal(original.Id, replay.Id);
        Assert.Equal(2m, second.GetSnapshot().Products.Single().Stock);
    }

    [Fact]
    public void DuplicateBarcodeAndInvalidReferencesAreRejected()
    {
        var store = BasicStore(stock: 1);
        Assert.Throws<RetailValidationException>(() => store.SaveProduct(new Product("other", "منتج آخر", "barcode", "عام", 1, 1, 0), "tester"));
        Assert.Throws<RetailValidationException>(() => store.SaveExpense(new Expense("expense", "missing", "تشغيل", "اختبار", 10, default), "tester"));
        Assert.Throws<RetailValidationException>(() => store.SaveDeal(new Deal("deal", "missing", "فرصة", 10), "tester"));
    }

    [Fact]
    public void DemoSeedIsExplicitAndIdempotent()
    {
        var store = new SqliteRetailStore(_database);
        Assert.Empty(store.GetSnapshot().Products);
        store.SeedDemo();
        var first = store.GetSnapshot();
        store.SeedDemo();
        var second = store.GetSnapshot();
        Assert.Collection(second.Products, _ => { }, _ => { });
        Assert.Single(second.Invoices);
        Assert.Equal(first.Invoices.Single().Id, second.Invoices.Single().Id);
        Assert.Equal(first.Products.Select(x => x.Stock), second.Products.Select(x => x.Stock));
    }

    private SqliteRetailStore BasicStore(decimal stock, decimal salePrice = 10, decimal costPrice = 5, decimal tax = 0)
    {
        var store = new SqliteRetailStore(_database);
        store.SaveBranch(new Branch("branch", "الفرع الرئيسي"), "setup");
        store.SaveProduct(new Product("product", "منتج اختبار", "barcode", "عام", salePrice, costPrice, stock, 1, tax), "setup");
        return store;
    }

    private static bool TryCreate(SqliteRetailStore store, InvoiceRequest request)
    {
        try { store.CreateInvoice(request, "concurrent"); return true; }
        catch (RetailValidationException) { return false; }
    }
}
