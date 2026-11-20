namespace Crm.Retail.Core;

public record Customer(string Id, string Name, string Phone = "", string Email = "", string Address = "");
public record Supplier(string Id, string Name, string Phone = "", string Address = "");
public record Branch(string Id, string Name, string Address = "");
public record Product(string Id, string Name, string Barcode, string Category, decimal SalePrice, decimal CostPrice, decimal Stock, decimal ReorderLevel = 5, decimal TaxPercent = 0, string Unit = "قطعة");
public record InvoiceLineRequest(string ProductId, decimal Quantity, decimal DiscountPercent = 0);
public record InvoiceRequest(string RequestId, string BranchId, string? CustomerId, List<InvoiceLineRequest> Lines, decimal Paid, string PaymentMethod = "نقدي", string Notes = "");
public record InvoiceLine(string ProductId, string Description, decimal Quantity, decimal UnitPrice, decimal DiscountPercent, decimal TaxPercent, decimal Subtotal, decimal Discount, decimal Tax, decimal Total);
public record Invoice(string Id, string Number, string BranchId, string? CustomerId, string CustomerName, DateTimeOffset CreatedAt, List<InvoiceLine> Lines, decimal Subtotal, decimal Discount, decimal Tax, decimal Total, decimal Paid, decimal Balance, string PaymentMethod, string Notes, bool Returned = false);
public record PurchaseLineRequest(string ProductId, decimal Quantity, decimal UnitCost);
public record PurchaseRequest(string RequestId, string BranchId, string SupplierId, List<PurchaseLineRequest> Lines, decimal Paid, string Notes = "");
public record Purchase(string Id, string Number, string BranchId, string SupplierId, DateTimeOffset CreatedAt, List<PurchaseLineRequest> Lines, decimal Total, decimal Paid, decimal Balance, string Notes);
public record Expense(string Id, string BranchId, string Category, string Description, decimal Amount, DateTimeOffset CreatedAt);
public record Deal(string Id, string CustomerId, string Title, decimal Value, string Stage = "جديد", string Notes = "");
public record AuditEntry(string Id, DateTimeOffset CreatedAt, string Actor, string Action, string Detail);
public record StockAdjustment(string ProductId, decimal QuantityDelta, string Reason);
public record PaymentRequest(string InvoiceId, decimal Amount);
public record RetailSnapshot(List<Customer> Customers, List<Supplier> Suppliers, List<Branch> Branches, List<Product> Products, List<Invoice> Invoices, List<Purchase> Purchases, List<Expense> Expenses, List<Deal> Deals, List<AuditEntry> Audit);
public record BusinessSettings(string Name = "ميزان CRM", string Address = "", string Phone = "", string TaxNumber = "", string Currency = "ج.م");

public interface IRetailStore
{
    RetailSnapshot GetSnapshot();
    BusinessSettings GetBusinessSettings();
    void SaveBusinessSettings(BusinessSettings settings, string actor);
    void SaveCustomer(Customer customer, string actor);
    void SaveSupplier(Supplier supplier, string actor);
    void SaveBranch(Branch branch, string actor);
    void SaveProduct(Product product, string actor);
    void AdjustStock(StockAdjustment adjustment, string actor);
    Invoice CreateInvoice(InvoiceRequest request, string actor);
    Invoice ReturnInvoice(string id, string actor);
    Invoice AddPayment(PaymentRequest request, string actor);
    Purchase CreatePurchase(PurchaseRequest request, string actor);
    void SaveExpense(Expense expense, string actor);
    void SaveDeal(Deal deal, string actor);
    void SeedDemo();
    void Backup(string destination);
}

public class RetailValidationException(string message) : Exception(message);

public record SetupRequest(string Username, string Password, string BusinessName, string PublicKeyPem);
public record LoginRequest(string Username, string Password, string DeviceId);
public record LoginResponse(string Token, string Username, string Role, string InstallationId, string LicenseStatus);
public record UserInfo(string Id, string Username, string Role, bool Active);
public record CreateUserRequest(string Username, string Password, string Role);
public record LicensePayload(string InstallationId, string Customer, DateTimeOffset IssuedAt, DateTimeOffset ExpiresAt, int MaxDevices, string Plan, string LicenseId);
public record LicenseStatus(string InstallationId, bool Active, string Message, DateTimeOffset? ExpiresAt, int MaxDevices, string Customer, bool Configured);
public record ActivationRequest(string Key);
public record ServerStatus(bool Configured, string InstallationId, string Version = "0.1.0");
