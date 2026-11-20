using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Crm.Retail.Core;

public sealed class SqliteRetailStore : IRetailStore
{
    private const int Busy = 5;
    private const int Locked = 6;
    private readonly string _databasePath;
    private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.General);

    public SqliteRetailStore(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath)) throw new ArgumentException("مسار قاعدة البيانات مطلوب.", nameof(databasePath));
        _databasePath = databasePath == ":memory:" ? databasePath : Path.GetFullPath(databasePath);
        if (_databasePath != ":memory:")
        {
            var directory = Path.GetDirectoryName(_databasePath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        }
        Initialize();
    }

    public RetailSnapshot GetSnapshot() => Read(connection =>
    {
        using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        var result = new RetailSnapshot(
            ReadCustomers(connection, transaction),
            ReadSuppliers(connection, transaction),
            ReadBranches(connection, transaction),
            ReadProducts(connection, transaction),
            ReadInvoices(connection, transaction),
            ReadPurchases(connection, transaction),
            ReadExpenses(connection, transaction),
            ReadDeals(connection, transaction),
            ReadAudit(connection, transaction));
        transaction.Commit();
        return result;
    });

    public BusinessSettings GetBusinessSettings() => Read(connection =>
    {
        using var command = Command(connection, "SELECT name, address, phone, tax_number, currency FROM settings WHERE id=1");
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new BusinessSettings(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4))
            : new BusinessSettings();
    });

    public void SaveBusinessSettings(BusinessSettings settings, string actor) => Write((connection, transaction) =>
    {
        ValidateSettings(settings);
        Execute(connection, transaction, "INSERT INTO settings(id,name,address,phone,tax_number,currency) VALUES(1,@name,@address,@phone,@tax,@currency) ON CONFLICT(id) DO UPDATE SET name=excluded.name,address=excluded.address,phone=excluded.phone,tax_number=excluded.tax_number,currency=excluded.currency",
            P("@name", settings.Name), P("@address", settings.Address), P("@phone", settings.Phone), P("@tax", settings.TaxNumber), P("@currency", settings.Currency));
        AddAudit(connection, transaction, actor, "settings.updated", settings.Name);
        return 0;
    });

    public void SaveCustomer(Customer customer, string actor) => Write((connection, transaction) =>
    {
        var id = EmptyId(customer.Id);
        ValidateName(customer.Name); ValidatePhone(customer.Phone); ValidateEmail(customer.Email);
        UpsertId(connection, transaction, "customers", id, customer.Id, "name", customer.Name, "phone", customer.Phone, "email", customer.Email, "address", customer.Address);
        AddAudit(connection, transaction, actor, "customer.saved", id);
        return 0;
    });

    public void SaveSupplier(Supplier supplier, string actor) => Write((connection, transaction) =>
    {
        var id = EmptyId(supplier.Id);
        ValidateName(supplier.Name); ValidatePhone(supplier.Phone);
        UpsertId(connection, transaction, "suppliers", id, supplier.Id, "name", supplier.Name, "phone", supplier.Phone, "address", supplier.Address);
        AddAudit(connection, transaction, actor, "supplier.saved", id);
        return 0;
    });

    public void SaveBranch(Branch branch, string actor) => Write((connection, transaction) =>
    {
        var id = EmptyId(branch.Id);
        ValidateName(branch.Name);
        UpsertId(connection, transaction, "branches", id, branch.Id, "name", branch.Name, "address", branch.Address);
        AddAudit(connection, transaction, actor, "branch.saved", id);
        return 0;
    });

    public void SaveProduct(Product product, string actor) => Write((connection, transaction) =>
    {
        var id = EmptyId(product.Id);
        ValidateName(product.Name);
        if (string.IsNullOrWhiteSpace(product.Barcode)) throw Invalid("الباركود مطلوب.");
        if (product.SalePrice < 0 || product.CostPrice < 0 || product.Stock < 0 || product.ReorderLevel < 0) throw Invalid("الأسعار والمخزون لا يمكن أن تكون سالبة.");
        if (product.TaxPercent is < 0 or > 100) throw Invalid("نسبة الضريبة يجب أن تكون بين 0 و100.");
        if (Exists(connection, transaction, "SELECT 1 FROM products WHERE id=@id", P("@id", id)))
        {
            var oldStock = DecimalValue(Scalar(connection, transaction, "SELECT stock FROM products WHERE id=@id", P("@id", id)));
            if (oldStock != product.Stock) throw Invalid("لا يمكن تعديل مخزون منتج موجود عبر حفظ المنتج؛ استخدم AdjustStock.");
            if (Exists(connection, transaction, "SELECT 1 FROM products WHERE barcode=@barcode AND id<>@id", P("@barcode", product.Barcode), P("@id", id))) throw Invalid("الباركود مستخدم بالفعل.");
            Execute(connection, transaction, "UPDATE products SET name=@name,barcode=@barcode,category=@category,sale_price=@sale,cost_price=@cost,reorder_level=@reorder,tax_percent=@tax,unit=@unit WHERE id=@id",
                P("@id", id), P("@name", product.Name), P("@barcode", product.Barcode), P("@category", product.Category), D("@sale", Money(product.SalePrice)), D("@cost", Money(product.CostPrice)), D("@reorder", Money(product.ReorderLevel)), D("@tax", Money(product.TaxPercent)), P("@unit", product.Unit));
        }
        else
        {
            if (Exists(connection, transaction, "SELECT 1 FROM products WHERE barcode=@barcode", P("@barcode", product.Barcode))) throw Invalid("الباركود مستخدم بالفعل.");
            Execute(connection, transaction, "INSERT INTO products(id,name,barcode,category,sale_price,cost_price,stock,reorder_level,tax_percent,unit) VALUES(@id,@name,@barcode,@category,@sale,@cost,@stock,@reorder,@tax,@unit)",
                P("@id", id), P("@name", product.Name), P("@barcode", product.Barcode), P("@category", product.Category), D("@sale", Money(product.SalePrice)), D("@cost", Money(product.CostPrice)), D("@stock", product.Stock), D("@reorder", Money(product.ReorderLevel)), D("@tax", Money(product.TaxPercent)), P("@unit", product.Unit));
        }
        AddAudit(connection, transaction, actor, "product.saved", id);
        return 0;
    });

    public void AdjustStock(StockAdjustment adjustment, string actor) => Write((connection, transaction) =>
    {
        if (string.IsNullOrWhiteSpace(adjustment.ProductId) || !Exists(connection, transaction, "SELECT 1 FROM products WHERE id=@id", P("@id", adjustment.ProductId))) throw Invalid("المنتج غير موجود.");
        if (adjustment.QuantityDelta == 0 || string.IsNullOrWhiteSpace(adjustment.Reason)) throw Invalid("تعديل المخزون وسببه مطلوبان.");
        var changed = Execute(connection, transaction, "UPDATE products SET stock=stock+@delta WHERE id=@id AND stock+@delta>=0", D("@delta", adjustment.QuantityDelta), P("@id", adjustment.ProductId));
        if (changed != 1) throw Invalid("لا يمكن أن يصبح المخزون سالباً.");
        AddAudit(connection, transaction, actor, "stock.adjusted", $"{adjustment.ProductId}: {adjustment.QuantityDelta} - {adjustment.Reason}");
        return 0;
    });

    public Invoice CreateInvoice(InvoiceRequest request, string actor) => Write((connection, transaction) =>
    {
        ValidateRequestId(request.RequestId);
        var fingerprint = Fingerprint(request);
        var existing = FindRequest(connection, transaction, "sale", request.RequestId);
        if (existing is not null)
        {
            var row = existing.Value;
            if (row.Fingerprint != fingerprint) throw Invalid("تم استخدام RequestId لطلب مختلف.");
            return ReadInvoice(connection, transaction, row.EntityId) ?? throw Invalid("تعذر استعادة الفاتورة المحفوظة.");
        }
        RequireBranch(connection, transaction, request.BranchId);
        if (request.CustomerId is not null) RequireCustomer(connection, transaction, request.CustomerId);
        var lines = NormalizeInvoiceLines(connection, transaction, request.Lines);
        var total = lines.Sum(x => x.Total);
        if (request.Paid < 0) throw Invalid("المبلغ المدفوع لا يمكن أن يكون سالباً.");
        var paid = Money(request.Paid);
        if (paid > total) throw Invalid("المدفوع لا يمكن أن يتجاوز الإجمالي.");
        var id = Guid.NewGuid().ToString("N");
        Execute(connection, transaction, "INSERT OR IGNORE INTO request_fingerprints(kind,request_id,fingerprint,entity_id) VALUES('sale',@request,@fingerprint,@entity)", P("@request", request.RequestId), P("@fingerprint", fingerprint), P("@entity", id));
        var requestRow = FindRequest(connection, transaction, "sale", request.RequestId)!;
        if (requestRow.Value.Fingerprint != fingerprint) throw Invalid("تم استخدام RequestId لطلب مختلف.");
        if (requestRow.Value.EntityId != id) return ReadInvoice(connection, transaction, requestRow.Value.EntityId)!;
        foreach (var line in lines)
        {
            if (Execute(connection, transaction, "UPDATE products SET stock=stock-@qty WHERE id=@id AND stock>=@qty", D("@qty", line.Quantity), P("@id", line.ProductId)) != 1) throw Invalid("المخزون غير كافٍ.");
        }
        var number = NextNumber(connection, transaction, "invoice", "INV");
        var created = DateTimeOffset.UtcNow;
        Execute(connection, transaction, "INSERT INTO invoices(id,number,request_id,branch_id,customer_id,created_at,subtotal,discount,tax,total,paid,payment_method,notes,returned) VALUES(@id,@number,@request,@branch,@customer,@created,@subtotal,@discount,@tax,@total,@paid,@method,@notes,0)",
            P("@id", id), P("@number", number), P("@request", request.RequestId), P("@branch", request.BranchId), P("@customer", request.CustomerId), P("@created", created.ToString("O")), D("@subtotal", lines.Sum(x => x.Subtotal)), D("@discount", lines.Sum(x => x.Discount)), D("@tax", lines.Sum(x => x.Tax)), D("@total", total), D("@paid", paid), P("@method", request.PaymentMethod), P("@notes", request.Notes));
        InsertInvoiceLines(connection, transaction, id, lines);
        AddAudit(connection, transaction, actor, "invoice.created", number);
        return ReadInvoice(connection, transaction, id)!;
    });

    public Invoice ReturnInvoice(string id, string actor) => Write((connection, transaction) =>
    {
        var invoice = ReadInvoice(connection, transaction, id) ?? throw Invalid("الفاتورة غير موجودة.");
        if (invoice.Returned) throw Invalid("تم إرجاع الفاتورة من قبل.");
        foreach (var line in invoice.Lines) Execute(connection, transaction, "UPDATE products SET stock=stock+@qty WHERE id=@id", D("@qty", line.Quantity), P("@id", line.ProductId));
        Execute(connection, transaction, "UPDATE invoices SET returned=1 WHERE id=@id AND returned=0", P("@id", id));
        AddAudit(connection, transaction, actor, "invoice.returned", invoice.Number);
        return ReadInvoice(connection, transaction, id)!;
    });

    public Invoice AddPayment(PaymentRequest request, string actor) => Write((connection, transaction) =>
    {
        var amount = Money(request.Amount);
        if (amount <= 0) throw Invalid("قيمة الدفعة يجب أن تكون أكبر من صفر.");
        var invoice = ReadInvoice(connection, transaction, request.InvoiceId) ?? throw Invalid("الفاتورة غير موجودة.");
        if (invoice.Returned) throw Invalid("لا يمكن دفع فاتورة مرتجعة.");
        if (invoice.Paid + amount > invoice.Total) throw Invalid("الدفعة تتجاوز الرصيد.");
        Execute(connection, transaction, "UPDATE invoices SET paid=paid+@amount WHERE id=@id AND returned=0 AND paid+@amount<=total", D("@amount", amount), P("@id", request.InvoiceId));
        AddAudit(connection, transaction, actor, "invoice.payment", $"{invoice.Number}: {amount}");
        return ReadInvoice(connection, transaction, request.InvoiceId)!;
    });

    public Purchase CreatePurchase(PurchaseRequest request, string actor) => Write((connection, transaction) =>
    {
        ValidateRequestId(request.RequestId);
        var fingerprint = Fingerprint(request);
        var existing = FindRequest(connection, transaction, "purchase", request.RequestId);
        if (existing is not null)
        {
            var row = existing.Value;
            if (row.Fingerprint != fingerprint) throw Invalid("تم استخدام RequestId لطلب مختلف.");
            return ReadPurchase(connection, transaction, row.EntityId) ?? throw Invalid("تعذر استعادة المشتريات المحفوظة.");
        }
        RequireBranch(connection, transaction, request.BranchId); RequireSupplier(connection, transaction, request.SupplierId);
        var lines = NormalizePurchaseLines(connection, transaction, request.Lines);
        var total = Money(lines.Sum(x => x.Quantity * x.UnitCost));
        if (request.Paid < 0) throw Invalid("المبلغ المدفوع لا يمكن أن يكون سالباً.");
        var paid = Money(request.Paid);
        if (paid > total) throw Invalid("المدفوع لا يمكن أن يتجاوز إجمالي المشتريات.");
        var id = Guid.NewGuid().ToString("N");
        Execute(connection, transaction, "INSERT OR IGNORE INTO request_fingerprints(kind,request_id,fingerprint,entity_id) VALUES('purchase',@request,@fingerprint,@entity)", P("@request", request.RequestId), P("@fingerprint", fingerprint), P("@entity", id));
        var requestRow = FindRequest(connection, transaction, "purchase", request.RequestId)!;
        if (requestRow.Value.Fingerprint != fingerprint) throw Invalid("تم استخدام RequestId لطلب مختلف.");
        if (requestRow.Value.EntityId != id) return ReadPurchase(connection, transaction, requestRow.Value.EntityId)!;
        foreach (var line in lines)
        {
            Execute(connection, transaction, "UPDATE products SET stock=stock+@qty,cost_price=@cost WHERE id=@id", D("@qty", line.Quantity), D("@cost", line.UnitCost), P("@id", line.ProductId));
        }
        var number = NextNumber(connection, transaction, "purchase", "PUR");
        var created = DateTimeOffset.UtcNow;
        Execute(connection, transaction, "INSERT INTO purchases(id,number,request_id,branch_id,supplier_id,created_at,total,paid,notes) VALUES(@id,@number,@request,@branch,@supplier,@created,@total,@paid,@notes)", P("@id", id), P("@number", number), P("@request", request.RequestId), P("@branch", request.BranchId), P("@supplier", request.SupplierId), P("@created", created.ToString("O")), D("@total", total), D("@paid", paid), P("@notes", request.Notes));
        foreach (var line in lines) Execute(connection, transaction, "INSERT INTO purchase_lines(purchase_id,product_id,quantity,unit_cost) VALUES(@purchase,@product,@qty,@cost)", P("@purchase", id), P("@product", line.ProductId), D("@qty", line.Quantity), D("@cost", line.UnitCost));
        AddAudit(connection, transaction, actor, "purchase.created", number);
        return ReadPurchase(connection, transaction, id)!;
    });

    public void SaveExpense(Expense expense, string actor) => Write((connection, transaction) =>
    {
        var id = EmptyId(expense.Id); RequireBranch(connection, transaction, expense.BranchId);
        if (string.IsNullOrWhiteSpace(expense.Category) || string.IsNullOrWhiteSpace(expense.Description) || expense.Amount <= 0) throw Invalid("بيانات المصروف غير صالحة.");
        var created = expense.CreatedAt == default ? DateTimeOffset.UtcNow : expense.CreatedAt;
        Execute(connection, transaction, "INSERT INTO expenses(id,branch_id,category,description,amount,created_at) VALUES(@id,@branch,@category,@description,@amount,@created) ON CONFLICT(id) DO UPDATE SET branch_id=excluded.branch_id,category=excluded.category,description=excluded.description,amount=excluded.amount,created_at=excluded.created_at", P("@id", id), P("@branch", expense.BranchId), P("@category", expense.Category), P("@description", expense.Description), D("@amount", Money(expense.Amount)), P("@created", created.ToString("O")));
        AddAudit(connection, transaction, actor, "expense.saved", id);
        return 0;
    });

    public void SaveDeal(Deal deal, string actor) => Write((connection, transaction) =>
    {
        var id = EmptyId(deal.Id); RequireCustomer(connection, transaction, deal.CustomerId);
        if (string.IsNullOrWhiteSpace(deal.Title) || deal.Value < 0) throw Invalid("بيانات الفرصة غير صالحة.");
        Execute(connection, transaction, "INSERT INTO deals(id,customer_id,title,value,stage,notes) VALUES(@id,@customer,@title,@value,@stage,@notes) ON CONFLICT(id) DO UPDATE SET customer_id=excluded.customer_id,title=excluded.title,value=excluded.value,stage=excluded.stage,notes=excluded.notes", P("@id", id), P("@customer", deal.CustomerId), P("@title", deal.Title), D("@value", Money(deal.Value)), P("@stage", deal.Stage), P("@notes", deal.Notes));
        AddAudit(connection, transaction, actor, "deal.saved", id);
        return 0;
    });

    public void SeedDemo()
    {
        const string branch = "demo-branch"; const string customer = "demo-customer"; const string supplier = "demo-supplier";
        const string product1 = "demo-product-coffee"; const string product2 = "demo-product-tea";
        SaveBusinessSettings(new BusinessSettings("متجر النخبة", "القاهرة - مدينة نصر", "+201001234567", "302-123-456", "ج.م"), "demo");
        SaveBranch(new Branch(branch, "فرع مدينة نصر", "شارع عباس العقاد"), "demo");
        SaveCustomer(new Customer(customer, "أحمد محمود", "+201001112233", "ahmed@example.com", "القاهرة"), "demo");
        SaveSupplier(new Supplier(supplier, "شركة الضيافة العربية", "+201009998877", "الجيزة"), "demo");
        var existingProducts = GetSnapshot().Products.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        if (!existingProducts.Contains(product1)) SaveProduct(new Product(product1, "قهوة عربية فاخرة", "622100000001", "مشروبات", 85, 55, 0, 5, 14, "عبوة"), "demo");
        if (!existingProducts.Contains(product2)) SaveProduct(new Product(product2, "شاي أخضر", "622100000002", "مشروبات", 45, 28, 0, 5, 14, "عبوة"), "demo");
        SaveDeal(new Deal("demo-deal", customer, "توريد شهري للمكتب", 2500, "تفاوض", "عرض تجريبي"), "demo");
        if (!GetSnapshot().Purchases.Any(x => x.Lines.Any(l => l.ProductId == product1)))
            CreatePurchase(new PurchaseRequest("demo-purchase", branch, supplier, new List<PurchaseLineRequest> { new(product1, 20, 55), new(product2, 30, 28) }, 0, "مشتريات تجريبية"), "demo");
        if (!GetSnapshot().Invoices.Any(x => x.Lines.Any(l => l.ProductId == product1)))
            CreateInvoice(new InvoiceRequest("demo-sale", branch, customer, new List<InvoiceLineRequest> { new(product1, 2, 0), new(product2, 1, 0) }, 0, "آجل", "بيع تجريبي"), "demo");
    }

    public void Backup(string destination)
    {
        if (string.IsNullOrWhiteSpace(destination)) throw new ArgumentException("مسار النسخة الاحتياطية مطلوب.", nameof(destination));
        var full = Path.GetFullPath(destination);
        if (string.Equals(full, _databasePath, StringComparison.OrdinalIgnoreCase)) throw Invalid("مسار النسخة يجب أن يختلف عن قاعدة البيانات.");
        var directory = Path.GetDirectoryName(full); if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        Retry(() =>
        {
            using var source = Open(); using var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = full, Mode = SqliteOpenMode.ReadWriteCreate }.ToString());
            target.Open(); source.BackupDatabase(target); return 0;
        });
    }

    private void Initialize() => Retry(() =>
    {
        using var connection = Open();
        Execute(connection, null, @"CREATE TABLE IF NOT EXISTS settings(id INTEGER PRIMARY KEY CHECK(id=1),name TEXT NOT NULL,address TEXT NOT NULL,phone TEXT NOT NULL,tax_number TEXT NOT NULL,currency TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS customers(id TEXT PRIMARY KEY,name TEXT NOT NULL,phone TEXT NOT NULL,email TEXT NOT NULL,address TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS suppliers(id TEXT PRIMARY KEY,name TEXT NOT NULL,phone TEXT NOT NULL,address TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS branches(id TEXT PRIMARY KEY,name TEXT NOT NULL,address TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS products(id TEXT PRIMARY KEY,name TEXT NOT NULL,barcode TEXT NOT NULL UNIQUE,category TEXT NOT NULL,sale_price REAL NOT NULL,cost_price REAL NOT NULL,stock REAL NOT NULL,reorder_level REAL NOT NULL,tax_percent REAL NOT NULL,unit TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS invoices(id TEXT PRIMARY KEY,number TEXT NOT NULL UNIQUE,request_id TEXT NOT NULL UNIQUE,branch_id TEXT NOT NULL REFERENCES branches(id),customer_id TEXT REFERENCES customers(id),created_at TEXT NOT NULL,subtotal REAL NOT NULL,discount REAL NOT NULL,tax REAL NOT NULL,total REAL NOT NULL,paid REAL NOT NULL,payment_method TEXT NOT NULL,notes TEXT NOT NULL,returned INTEGER NOT NULL DEFAULT 0);
CREATE TABLE IF NOT EXISTS invoice_lines(invoice_id TEXT NOT NULL REFERENCES invoices(id),product_id TEXT NOT NULL REFERENCES products(id),description TEXT NOT NULL,quantity REAL NOT NULL,unit_price REAL NOT NULL,discount_percent REAL NOT NULL,tax_percent REAL NOT NULL,subtotal REAL NOT NULL,discount REAL NOT NULL,tax REAL NOT NULL,total REAL NOT NULL,PRIMARY KEY(invoice_id,product_id));
CREATE TABLE IF NOT EXISTS purchases(id TEXT PRIMARY KEY,number TEXT NOT NULL UNIQUE,request_id TEXT NOT NULL UNIQUE,branch_id TEXT NOT NULL REFERENCES branches(id),supplier_id TEXT NOT NULL REFERENCES suppliers(id),created_at TEXT NOT NULL,total REAL NOT NULL,paid REAL NOT NULL,notes TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS purchase_lines(purchase_id TEXT NOT NULL REFERENCES purchases(id),product_id TEXT NOT NULL REFERENCES products(id),quantity REAL NOT NULL,unit_cost REAL NOT NULL,PRIMARY KEY(purchase_id,product_id));
CREATE TABLE IF NOT EXISTS expenses(id TEXT PRIMARY KEY,branch_id TEXT NOT NULL REFERENCES branches(id),category TEXT NOT NULL,description TEXT NOT NULL,amount REAL NOT NULL,created_at TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS deals(id TEXT PRIMARY KEY,customer_id TEXT NOT NULL REFERENCES customers(id),title TEXT NOT NULL,value REAL NOT NULL,stage TEXT NOT NULL,notes TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS audit(id TEXT PRIMARY KEY,created_at TEXT NOT NULL,actor TEXT NOT NULL,action TEXT NOT NULL,detail TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS sequences(name TEXT PRIMARY KEY,value INTEGER NOT NULL);
CREATE TABLE IF NOT EXISTS request_fingerprints(kind TEXT NOT NULL,request_id TEXT NOT NULL,fingerprint TEXT NOT NULL,entity_id TEXT NOT NULL,PRIMARY KEY(kind,request_id));
CREATE INDEX IF NOT EXISTS ix_audit_created ON audit(created_at DESC);
CREATE INDEX IF NOT EXISTS ix_invoice_lines_product ON invoice_lines(product_id);
INSERT OR IGNORE INTO sequences(name,value) VALUES('invoice',0),('purchase',0);");
        return 0;
    });

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _databasePath, Mode = SqliteOpenMode.ReadWriteCreate, Cache = SqliteCacheMode.Shared, DefaultTimeout = 10 }.ToString());
        connection.Open();
        using (var command = connection.CreateCommand()) { command.CommandText = "PRAGMA busy_timeout=10000; PRAGMA foreign_keys=ON; PRAGMA journal_mode=WAL;"; command.ExecuteNonQuery(); }
        return connection;
    }

    private T Read<T>(Func<SqliteConnection, T> action) => Retry(() => { using var connection = Open(); return action(connection); });
    private T Write<T>(Func<SqliteConnection, SqliteTransaction, T> action) => Retry(() =>
    {
        using var connection = Open(); using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        try { var result = action(connection, transaction); transaction.Commit(); return result; }
        catch { try { transaction.Rollback(); } catch { } throw; }
    });

    private T Retry<T>(Func<T> action)
    {
        for (var attempt = 0; ; attempt++)
        {
            try { return action(); }
            catch (SqliteException ex) when ((ex.SqliteErrorCode == Busy || ex.SqliteErrorCode == Locked) && attempt < 8) { Thread.Sleep(25 * (attempt + 1)); }
        }
    }

    private static SqliteCommand Command(SqliteConnection connection, string sql, SqliteTransaction? transaction = null, params SqliteParameter[] parameters)
    {
        var command = connection.CreateCommand(); command.CommandText = sql; command.Transaction = transaction; command.Parameters.AddRange(parameters); return command;
    }
    private static SqliteParameter P(string name, object? value) => new(name, value ?? DBNull.Value);
    private static SqliteParameter D(string name, decimal value) => new(name, SqliteType.Real) { Value = (double)value };
    private static object? Scalar(SqliteConnection c, SqliteTransaction? t, string sql, params SqliteParameter[] p) { using var x = Command(c, sql, t, p); return x.ExecuteScalar(); }
    private static bool Exists(SqliteConnection c, SqliteTransaction? t, string sql, params SqliteParameter[] p) => Scalar(c, t, sql, p) is not null;
    private static int Execute(SqliteConnection c, SqliteTransaction? t, string sql, params SqliteParameter[] p) { using var x = Command(c, sql, t, p); return x.ExecuteNonQuery(); }

    private static void UpsertId(SqliteConnection c, SqliteTransaction t, string table, string id, string originalId, params object[] fields)
    {
        var columns = new List<string> { "id" }; var values = new List<string> { "@id" }; var parameters = new List<SqliteParameter> { P("@id", id) };
        for (var i = 0; i < fields.Length; i += 2) { var name = (string)fields[i]; columns.Add(name); values.Add("@p" + i); parameters.Add(P("@p" + i, fields[i + 1])); }
        var updates = columns.Skip(1).Select(x => $"{x}=excluded.{x}");
        Execute(c, t, $"INSERT INTO {table}({string.Join(',', columns)}) VALUES({string.Join(',', values)}) ON CONFLICT(id) DO UPDATE SET {string.Join(',', updates)}", parameters.ToArray());
    }

    private static string EmptyId(string id) => string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString("N") : id;
    private static RetailValidationException Invalid(string message) => new(message);
    private static decimal Money(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
    private static decimal DecimalValue(object? value) => value is null || value is DBNull ? 0 : Convert.ToDecimal(value, CultureInfo.InvariantCulture);
    private static void ValidateName(string value) { if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > 200) throw Invalid("الاسم مطلوب."); }
    private static void ValidatePhone(string value) { if (string.IsNullOrWhiteSpace(value)) return; var digits = value.Count(char.IsDigit); if (digits < 5 || value.Length > 30 || value.Any(c => !char.IsDigit(c) && !" +-()".Contains(c))) throw Invalid("رقم الهاتف غير صالح."); }
    private static void ValidateEmail(string value) { if (!string.IsNullOrWhiteSpace(value) && (!value.Contains('@') || value.Length > 200)) throw Invalid("البريد الإلكتروني غير صالح."); }
    private static void ValidateSettings(BusinessSettings s) { ValidateName(s.Name); ValidatePhone(s.Phone); if (string.IsNullOrWhiteSpace(s.Currency)) throw Invalid("العملة مطلوبة."); }
    private static void ValidateRequestId(string id) { if (string.IsNullOrWhiteSpace(id)) throw Invalid("RequestId مطلوب."); }
    private static void RequireBranch(SqliteConnection c, SqliteTransaction t, string id) { if (string.IsNullOrWhiteSpace(id) || !Exists(c, t, "SELECT 1 FROM branches WHERE id=@id", P("@id", id))) throw Invalid("الفرع غير موجود."); }
    private static void RequireCustomer(SqliteConnection c, SqliteTransaction t, string id) { if (string.IsNullOrWhiteSpace(id) || !Exists(c, t, "SELECT 1 FROM customers WHERE id=@id", P("@id", id))) throw Invalid("العميل غير موجود."); }
    private static void RequireSupplier(SqliteConnection c, SqliteTransaction t, string id) { if (string.IsNullOrWhiteSpace(id) || !Exists(c, t, "SELECT 1 FROM suppliers WHERE id=@id", P("@id", id))) throw Invalid("المورد غير موجود."); }

    private sealed record CalculatedInvoiceLine(string ProductId, string Description, decimal Quantity, decimal UnitPrice, decimal DiscountPercent, decimal TaxPercent, decimal Subtotal, decimal Discount, decimal Tax, decimal Total);
    private static List<CalculatedInvoiceLine> NormalizeInvoiceLines(SqliteConnection c, SqliteTransaction t, List<InvoiceLineRequest> requests)
    {
        if (requests is null || requests.Count == 0) throw Invalid("يجب إضافة صنف واحد على الأقل.");
        var grouped = requests.GroupBy(x => x.ProductId).Select(g => (ProductId: g.Key, Quantity: g.Sum(x => x.Quantity), Discount: g.Select(x => x.DiscountPercent).Distinct().Count() == 1 ? g.First().DiscountPercent : throw Invalid("نسبة الخصم يجب أن تكون موحدة للصنف المكرر."))).ToList();
        var result = new List<CalculatedInvoiceLine>();
        foreach (var item in grouped)
        {
            if (string.IsNullOrWhiteSpace(item.ProductId) || item.Quantity <= 0 || item.Discount is < 0 or > 100) throw Invalid("كمية أو خصم غير صالح.");
            using var command = Command(c, "SELECT name,sale_price,tax_percent FROM products WHERE id=@id", t, P("@id", item.ProductId)); using var r = command.ExecuteReader();
            if (!r.Read()) throw Invalid("المنتج غير موجود.");
            var unit = Money(DecimalValue(r.GetValue(1))); var taxPercent = Money(DecimalValue(r.GetValue(2))); var subtotal = Money(item.Quantity * unit); var discount = Money(subtotal * item.Discount / 100m); var tax = Money((subtotal - discount) * taxPercent / 100m); var total = Money(subtotal - discount + tax);
            result.Add(new(item.ProductId, r.GetString(0), item.Quantity, unit, Money(item.Discount), taxPercent, subtotal, discount, tax, total));
        }
        return result;
    }

    private sealed record NormalizedPurchaseLine(string ProductId, decimal Quantity, decimal UnitCost);
    private static List<NormalizedPurchaseLine> NormalizePurchaseLines(SqliteConnection c, SqliteTransaction t, List<PurchaseLineRequest> requests)
    {
        if (requests is null || requests.Count == 0) throw Invalid("يجب إضافة صنف مشتريات واحد على الأقل.");
        var result = new List<NormalizedPurchaseLine>();
        foreach (var group in requests.GroupBy(x => x.ProductId))
        {
            if (string.IsNullOrWhiteSpace(group.Key) || group.Any(x => x.Quantity <= 0 || x.UnitCost < 0)) throw Invalid("كمية أو تكلفة شراء غير صالحة.");
            if (!Exists(c, t, "SELECT 1 FROM products WHERE id=@id", P("@id", group.Key))) throw Invalid("المنتج غير موجود.");
            var quantity = group.Sum(x => x.Quantity); var cost = Money(group.Sum(x => x.Quantity * x.UnitCost) / quantity);
            result.Add(new(group.Key, quantity, cost));
        }
        return result;
    }

    private static void InsertInvoiceLines(SqliteConnection c, SqliteTransaction t, string invoiceId, IEnumerable<CalculatedInvoiceLine> lines)
    {
        foreach (var line in lines) Execute(c, t, "INSERT INTO invoice_lines(invoice_id,product_id,description,quantity,unit_price,discount_percent,tax_percent,subtotal,discount,tax,total) VALUES(@invoice,@product,@description,@qty,@unit,@discount_percent,@tax_percent,@subtotal,@discount,@tax,@total)", P("@invoice", invoiceId), P("@product", line.ProductId), P("@description", line.Description), D("@qty", line.Quantity), D("@unit", line.UnitPrice), D("@discount_percent", line.DiscountPercent), D("@tax_percent", line.TaxPercent), D("@subtotal", line.Subtotal), D("@discount", line.Discount), D("@tax", line.Tax), D("@total", line.Total));
    }

    private static string NextNumber(SqliteConnection c, SqliteTransaction t, string sequence, string prefix)
    {
        Execute(c, t, "UPDATE sequences SET value=value+1 WHERE name=@name", P("@name", sequence));
        var value = Convert.ToInt64(Scalar(c, t, "SELECT value FROM sequences WHERE name=@name", P("@name", sequence)), CultureInfo.InvariantCulture);
        return $"{prefix}-{value:000000}";
    }

    private static void AddAudit(SqliteConnection c, SqliteTransaction t, string actor, string action, string detail) => Execute(c, t, "INSERT INTO audit(id,created_at,actor,action,detail) VALUES(@id,@created,@actor,@action,@detail)", P("@id", Guid.NewGuid().ToString("N")), P("@created", DateTimeOffset.UtcNow.ToString("O")), P("@actor", string.IsNullOrWhiteSpace(actor) ? "system" : actor), P("@action", action), P("@detail", detail));
    private static string Fingerprint<T>(T value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
    private static (string Fingerprint, string EntityId)? FindRequest(SqliteConnection c, SqliteTransaction t, string kind, string requestId)
    {
        using var command = Command(c, "SELECT fingerprint,entity_id FROM request_fingerprints WHERE kind=@kind AND request_id=@request", t, P("@kind", kind), P("@request", requestId)); using var reader = command.ExecuteReader();
        return reader.Read() ? (reader.GetString(0), reader.GetString(1)) : null;
    }

    private static Invoice? ReadInvoice(SqliteConnection c, SqliteTransaction? t, string id)
    {
        string invoiceId, number, branchId, customerName, createdAt, paymentMethod, notes; string? customerId; decimal subtotal, discount, tax, total, paid; bool returned;
        using (var command = Command(c, "SELECT i.id,i.number,i.branch_id,i.customer_id,COALESCE(c.name,''),i.created_at,i.subtotal,i.discount,i.tax,i.total,i.paid,i.payment_method,i.notes,i.returned FROM invoices i LEFT JOIN customers c ON c.id=i.customer_id WHERE i.id=@id", t, P("@id", id)))
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read()) return null;
            invoiceId = reader.GetString(0); number = reader.GetString(1); branchId = reader.GetString(2); customerId = reader.IsDBNull(3) ? null : reader.GetString(3); customerName = reader.GetString(4); createdAt = reader.GetString(5); subtotal = DecimalValue(reader.GetValue(6)); discount = DecimalValue(reader.GetValue(7)); tax = DecimalValue(reader.GetValue(8)); total = DecimalValue(reader.GetValue(9)); paid = DecimalValue(reader.GetValue(10)); paymentMethod = reader.GetString(11); notes = reader.GetString(12); returned = reader.GetInt64(13) != 0;
        }
        var lines = new List<InvoiceLine>(); using var lineCommand = Command(c, "SELECT product_id,description,quantity,unit_price,discount_percent,tax_percent,subtotal,discount,tax,total FROM invoice_lines WHERE invoice_id=@id ORDER BY rowid", t, P("@id", id)); using var lineReader = lineCommand.ExecuteReader();
        while (lineReader.Read()) lines.Add(new(lineReader.GetString(0), lineReader.GetString(1), DecimalValue(lineReader.GetValue(2)), DecimalValue(lineReader.GetValue(3)), DecimalValue(lineReader.GetValue(4)), DecimalValue(lineReader.GetValue(5)), DecimalValue(lineReader.GetValue(6)), DecimalValue(lineReader.GetValue(7)), DecimalValue(lineReader.GetValue(8)), DecimalValue(lineReader.GetValue(9))));
        return new Invoice(invoiceId, number, branchId, customerId, customerName, DateTimeOffset.Parse(createdAt, CultureInfo.InvariantCulture), lines, subtotal, discount, tax, total, paid, Money(total - paid), paymentMethod, notes, returned);
    }

    private static Purchase? ReadPurchase(SqliteConnection c, SqliteTransaction? t, string id)
    {
        string purchaseId, number, branchId, supplierId, createdAt, notes; decimal total, paid;
        using (var command = Command(c, "SELECT id,number,branch_id,supplier_id,created_at,total,paid,notes FROM purchases WHERE id=@id", t, P("@id", id)))
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read()) return null;
            purchaseId = reader.GetString(0); number = reader.GetString(1); branchId = reader.GetString(2); supplierId = reader.GetString(3); createdAt = reader.GetString(4); total = DecimalValue(reader.GetValue(5)); paid = DecimalValue(reader.GetValue(6)); notes = reader.GetString(7);
        }
        var lines = new List<PurchaseLineRequest>(); using var lineCommand = Command(c, "SELECT product_id,quantity,unit_cost FROM purchase_lines WHERE purchase_id=@id ORDER BY rowid", t, P("@id", id)); using var lineReader = lineCommand.ExecuteReader(); while (lineReader.Read()) lines.Add(new(lineReader.GetString(0), DecimalValue(lineReader.GetValue(1)), DecimalValue(lineReader.GetValue(2))));
        return new Purchase(purchaseId, number, branchId, supplierId, DateTimeOffset.Parse(createdAt, CultureInfo.InvariantCulture), lines, total, paid, Money(total - paid), notes);
    }

    private static List<Customer> ReadCustomers(SqliteConnection c, SqliteTransaction t) { var list = new List<Customer>(); using var x = Command(c, "SELECT id,name,phone,email,address FROM customers ORDER BY name", t); using var r = x.ExecuteReader(); while (r.Read()) list.Add(new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4))); return list; }
    private static List<Supplier> ReadSuppliers(SqliteConnection c, SqliteTransaction t) { var list = new List<Supplier>(); using var x = Command(c, "SELECT id,name,phone,address FROM suppliers ORDER BY name", t); using var r = x.ExecuteReader(); while (r.Read()) list.Add(new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3))); return list; }
    private static List<Branch> ReadBranches(SqliteConnection c, SqliteTransaction t) { var list = new List<Branch>(); using var x = Command(c, "SELECT id,name,address FROM branches ORDER BY name", t); using var r = x.ExecuteReader(); while (r.Read()) list.Add(new(r.GetString(0), r.GetString(1), r.GetString(2))); return list; }
    private static List<Product> ReadProducts(SqliteConnection c, SqliteTransaction t) { var list = new List<Product>(); using var x = Command(c, "SELECT id,name,barcode,category,sale_price,cost_price,stock,reorder_level,tax_percent,unit FROM products ORDER BY name", t); using var r = x.ExecuteReader(); while (r.Read()) list.Add(new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalValue(r.GetValue(4)), DecimalValue(r.GetValue(5)), DecimalValue(r.GetValue(6)), DecimalValue(r.GetValue(7)), DecimalValue(r.GetValue(8)), r.GetString(9))); return list; }
    private static List<Invoice> ReadInvoices(SqliteConnection c, SqliteTransaction t) { var list = new List<Invoice>(); using var x = Command(c, "SELECT id FROM invoices ORDER BY created_at", t); using var r = x.ExecuteReader(); var ids = new List<string>(); while (r.Read()) ids.Add(r.GetString(0)); foreach (var id in ids) { var invoice = ReadInvoice(c, t, id); if (invoice is not null) list.Add(invoice); } return list; }
    private static List<Purchase> ReadPurchases(SqliteConnection c, SqliteTransaction t) { var list = new List<Purchase>(); using var x = Command(c, "SELECT id FROM purchases ORDER BY created_at", t); using var r = x.ExecuteReader(); var ids = new List<string>(); while (r.Read()) ids.Add(r.GetString(0)); foreach (var id in ids) { var purchase = ReadPurchase(c, t, id); if (purchase is not null) list.Add(purchase); } return list; }
    private static List<Expense> ReadExpenses(SqliteConnection c, SqliteTransaction t) { var list = new List<Expense>(); using var x = Command(c, "SELECT id,branch_id,category,description,amount,created_at FROM expenses ORDER BY created_at", t); using var r = x.ExecuteReader(); while (r.Read()) list.Add(new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalValue(r.GetValue(4)), DateTimeOffset.Parse(r.GetString(5), CultureInfo.InvariantCulture))); return list; }
    private static List<Deal> ReadDeals(SqliteConnection c, SqliteTransaction t) { var list = new List<Deal>(); using var x = Command(c, "SELECT id,customer_id,title,value,stage,notes FROM deals ORDER BY title", t); using var r = x.ExecuteReader(); while (r.Read()) list.Add(new(r.GetString(0), r.GetString(1), r.GetString(2), DecimalValue(r.GetValue(3)), r.GetString(4), r.GetString(5))); return list; }
    private static List<AuditEntry> ReadAudit(SqliteConnection c, SqliteTransaction t) { var list = new List<AuditEntry>(); using var x = Command(c, "SELECT id,created_at,actor,action,detail FROM audit ORDER BY created_at DESC LIMIT 1000", t); using var r = x.ExecuteReader(); while (r.Read()) list.Add(new(r.GetString(0), DateTimeOffset.Parse(r.GetString(1), CultureInfo.InvariantCulture), r.GetString(2), r.GetString(3), r.GetString(4))); list.Reverse(); return list; }
}
