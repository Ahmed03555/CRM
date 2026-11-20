using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.Interactivity;
using Crm.Desktop.Services;
using Crm.Retail.Core;

namespace Crm.Desktop;

public partial class MainWindow : Window
{
    private readonly ApiClient _api;
    private RetailSnapshot? _snapshot;
    private BusinessSettings _business = new();
    private LicenseStatus? _license;
    private string _page = "overview";
    private string _notice = "";
    private readonly List<CartLine> _cart = [];
    private InvoiceRequest? _pendingInvoiceRequest;
    private PurchaseRequest? _pendingPurchaseRequest;
    private TextBlock? _noticeControl;
    private bool _busy;
    private bool _readOnly;
    private readonly bool _explicitDemo;
    private readonly bool _autoDemoLogin;

    private static readonly IBrush Canvas = Brush("#F8F7F5");
    private static readonly IBrush Ink = Brush("#161512");
    private static readonly IBrush Muted = Brush("#6D6A66");
    private static readonly IBrush Border = Brush("#E2E0DB");
    private static readonly IBrush White = Brush("#FFFFFF");
    private static readonly IBrush Orange = Brush("#995900");
    private static readonly IBrush OrangeBright = Brush("#FF9500");
    private static readonly IBrush Green = Brush("#27714A");
    private static readonly IBrush Red = Brush("#A33B32");

    public MainWindow()
    {
        InitializeComponent();
        var requestedSize = GetOptionValue("--screenshot-size");
        if (requestedSize is not null)
        {
            var parts = requestedSize.Split('x', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && double.TryParse(parts[0], out var width) && double.TryParse(parts[1], out var height))
            { Width = Math.Max(MinWidth, width); Height = Math.Max(MinHeight, height); }
        }
        var args = Environment.GetCommandLineArgs();
        _explicitDemo = args.Any(a => string.Equals(a, "--demo", StringComparison.OrdinalIgnoreCase));
        _autoDemoLogin = _explicitDemo && args.Any(a => string.Equals(a, "--auto-demo-login", StringComparison.OrdinalIgnoreCase));
        _api = new ApiClient(LocalConfigStore.Load());
        if (_explicitDemo) _api.Config.ServerUrl = "http://127.0.0.1:5271";
        Loaded += async (_, _) => await InitializeAsync();
    }

    private static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));
    private static Thickness T(double all) => new(all);
    private static Thickness T(double h, double v) => new(h, v);
    private static Thickness T(double l, double t, double r, double b) => new(l, t, r, b);

    private async Task InitializeAsync()
    {
        try
        {
            var status = await _api.StatusAsync();
            SetConnection(true, $"متصل · {status.Version}");
            if (!status.Configured)
            {
                ShowSetup();
                return;
            }
            if (_autoDemoLogin)
            {
                try { await LoginCoreAsync("admin", "MizanDemo123!"); return; }
                catch { }
            }
            ShowLogin();
        }
        catch (Exception ex)
        {
            SetConnection(false, "غير متصل");
            ShowLogin(ex.Message);
        }
    }

    private void SetConnection(bool connected, string text)
    {
        ConnectionText.Text = text;
        ConnectionText.Foreground = connected ? Brush("#B6E1BD") : Brush("#E2E0DB");
    }

    private void ShowSetup(string? error = null)
    {
        PrepareAuthShell("تهيئة السيرفر");
        MainContent.Children.Add(Header("إعداد ميزان", "أنشئ حساب المدير الأول واربط العميل بسيرفر المحل."));
        var panel = Surface();
        var form = new StackPanel { Spacing = 14, MaxWidth = 680 };
        form.Children.Add(Label("عنوان السيرفر"));
        var url = Input(_api.BaseUrl, "http://127.0.0.1:5271");
        form.Children.Add(url);
        form.Children.Add(Label("اسم المنشأة"));
        var business = Input("", "مثال: متجر الروضة");
        form.Children.Add(business);
        form.Children.Add(Label("اسم المستخدم المدير"));
        var user = Input("", "admin");
        form.Children.Add(user);
        form.Children.Add(Label("كلمة المرور"));
        var pass = Input("", "كلمة المرور"); pass.PasswordChar = '•';
        form.Children.Add(pass);
        form.Children.Add(Label("المفتاح العام PEM"));
        var pem = Input("", "-----BEGIN PUBLIC KEY-----"); pem.AcceptsReturn = true; pem.MinHeight = 110;
        form.Children.Add(pem);
        _ = PrefillOwnerPublicKeyAsync(pem);
        var feedback = ErrorText(error ?? ""); feedback.IsVisible = !string.IsNullOrWhiteSpace(error); form.Children.Add(feedback);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = T(0, 8, 0, 0) };
        var save = Primary("تهيئة السيرفر");
        save.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(user.Text) || string.IsNullOrWhiteSpace(pass.Text) || string.IsNullOrWhiteSpace(business.Text) || string.IsNullOrWhiteSpace(pem.Text))
            { feedback.Text = "أكمل الحقول المطلوبة قبل المتابعة."; feedback.IsVisible = true; return; }
            try
            {
                _api.SetServerUrl(url.Text ?? "");
                await _api.SetupAsync(new SetupRequest(user.Text!, pass.Text!, business.Text!, pem.Text!));
                ShowLogin("تم إعداد السيرفر. سجّل الدخول للمتابعة.");
            }
            catch (Exception ex) { feedback.Text = ex.Message; feedback.IsVisible = true; }
        };
        actions.Children.Add(save);
        var reconnect = Secondary("اختبار الاتصال");
        reconnect.Click += async (_, _) =>
        {
            try { _api.SetServerUrl(url.Text ?? ""); var status = await _api.StatusAsync(); SetConnection(true, $"متصل · {status.Version}"); feedback.Text = "الاتصال بالسيرفر متاح."; feedback.Foreground = Green; feedback.IsVisible = true; }
            catch (Exception ex) { feedback.Text = ex.Message; feedback.Foreground = Red; feedback.IsVisible = true; }
        };
        actions.Children.Add(reconnect);
        form.Children.Add(actions);
        panel.Child = form;
        MainContent.Children.Add(panel);
    }

    private async Task PrefillOwnerPublicKeyAsync(TextBox pem)
    {
        try
        {
            var remote = await _api.OwnerPublicKeyAsync();
            if (!string.IsNullOrWhiteSpace(remote)) { pem.Text = remote; return; }
        }
        catch { }
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "Crm.Retail.Security", "owner-public.pem"),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Crm.Retail.Security", "owner-public.pem")),
            Path.Combine(Directory.GetCurrentDirectory(), "Crm.Retail.Security", "owner-public.pem")
        };
        var local = candidates.FirstOrDefault(File.Exists);
        if (local is not null)
        {
            try { pem.Text = await File.ReadAllTextAsync(local); } catch { }
        }
    }

    private void ShowLogin(string? message = null)
    {
        PrepareAuthShell("تسجيل الدخول");
        MainContent.Children.Add(Header("مرحباً بك في ميزان", "أدخل بيانات حسابك للاتصال ببيانات المنشأة."));
        var panel = Surface();
        var form = new StackPanel { Spacing = 14, MaxWidth = 520 };
        form.Children.Add(Label("عنوان السيرفر"));
        var url = Input(_api.BaseUrl, "http://127.0.0.1:5271"); form.Children.Add(url);
        form.Children.Add(Label("اسم المستخدم"));
        var user = Input("", "اسم المستخدم"); form.Children.Add(user);
        form.Children.Add(Label("كلمة المرور"));
        var pass = Input("", "كلمة المرور"); pass.PasswordChar = '•'; form.Children.Add(pass);
        var feedback = NoticeText(message ?? ""); feedback.IsVisible = !string.IsNullOrWhiteSpace(message); form.Children.Add(feedback);
        var login = Primary("تسجيل الدخول");
        login.Click += async (_, _) =>
        {
            try
            {
                _api.SetServerUrl(url.Text ?? "");
                await LoginCoreAsync(user.Text ?? "", pass.Text ?? "");
            }
            catch (Exception ex) { feedback.Text = ex.Message; feedback.Foreground = Red; feedback.IsVisible = true; }
        };
        form.Children.Add(login);
        var test = Secondary("فحص حالة السيرفر");
        test.Click += async (_, _) =>
        {
            try { _api.SetServerUrl(url.Text ?? ""); var status = await _api.StatusAsync(); SetConnection(true, $"متصل · {status.Version}"); feedback.Text = status.Configured ? "السيرفر مهيأ. يمكنك تسجيل الدخول." : "السيرفر يحتاج إلى إعداد أولي."; feedback.Foreground = Orange; feedback.IsVisible = true; }
            catch (Exception ex) { feedback.Text = ex.Message; feedback.Foreground = Red; feedback.IsVisible = true; }
        };
        form.Children.Add(test);
        panel.Child = form; MainContent.Children.Add(panel);
    }

    private async Task LoginCoreAsync(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password)) throw new ApiException("أدخل اسم المستخدم وكلمة المرور.");
        var response = await _api.LoginAsync(new LoginRequest(username, password, _api.Config.DeviceId));
        SetConnection(true, "متصل · جلسة آمنة");
        UserNameText.Text = response.Username;
        RoleText.Text = response.Role == "admin" ? "مدير النظام" : "مستخدم";
        _license = await _api.LicenseAsync();
        _readOnly = !_explicitDemo && !_license.Active;
        _business = await _api.BusinessAsync();
        await RefreshSnapshotAsync();
        if (HasOption("--screenshot-cart")) PreloadScreenshotCart();
        ShowShell();
        var requestedPage = GetOptionValue("--screenshot-page");
        if (requestedPage is "overview" or "pos" or "inventory" or "contacts" or "invoices" or "purchases" or "expenses" or "deals" or "settings") Navigate(requestedPage);
        var screenshotPath = GetOptionValue("--screenshot");
        if (!string.IsNullOrWhiteSpace(screenshotPath)) await CaptureScreenshotAsync(screenshotPath);
    }

    private async Task CaptureScreenshotAsync(string path)
    {
        try
        {
            await Task.Delay(900);
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                var width = Math.Max(1, (int)Bounds.Width);
                var height = Math.Max(1, (int)Bounds.Height);
                using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
                bitmap.Render(this);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                bitmap.Save(path);
            });
            if (HasOption("--screenshot")) await Dispatcher.UIThread.InvokeAsync(Close);
        }
        catch (Exception ex) { ShowNotice($"تعذر حفظ لقطة الشاشة: {ex.Message}"); }
    }

    private static string? GetOptionValue(string option)
    {
        var args = Environment.GetCommandLineArgs();
        var index = Array.FindIndex(args, x => string.Equals(x, option, StringComparison.OrdinalIgnoreCase));
        return index >= 0 && index + 1 < args.Length && !args[index + 1].StartsWith("--", StringComparison.Ordinal) ? args[index + 1] : null;
    }

    private static bool HasOption(string option) => Environment.GetCommandLineArgs().Any(a => string.Equals(a, option, StringComparison.OrdinalIgnoreCase));

    private void PreloadScreenshotCart()
    {
        var product = _snapshot?.Products.FirstOrDefault(x => x.Stock > 0);
        if (product is not null) AddToCart(product);
    }

    private async Task RefreshSnapshotAsync()
    {
        try { _snapshot = await _api.SnapshotAsync(); SetConnection(true, "متصل · بيانات محدثة"); }
        catch (Exception ex) { SetConnection(false, "غير متصل"); ShowNotice(ex.Message); }
    }

    private void PrepareAuthShell(string caption)
    {
        PageCaption.Text = caption;
        NavHost.IsVisible = false; LogoutButton.IsVisible = false;
        UserNameText.Text = ""; RoleText.Text = "";
        MainContent.Children.Clear();
    }

    private void ShowShell()
    {
        NavHost.IsVisible = true; LogoutButton.IsVisible = true;
        ApplyRoleAccess();
        Navigate(_page);
    }

    private void ApplyRoleAccess()
    {
        var role = (_api.Role ?? "").ToLowerInvariant();
        foreach (var button in NavHost.Children.OfType<Button>())
        {
            button.IsVisible = button.Tag?.ToString() switch
            {
                "inventory" or "purchases" or "expenses" or "deals" => role is "manager" or "admin",
                "settings" => role == "admin",
                "contacts" or "pos" or "overview" or "invoices" => role is "cashier" or "manager" or "admin",
                _ => true
            };
        }
    }

    private async void RefreshClick(object? sender, RoutedEventArgs e)
    {
        await RefreshSnapshotAsync();
        if (_page == "pos" && _cart.Count > 0)
        {
            ShowNotice("تم تحديث بيانات السيرفر مع الحفاظ على مسودة السلة الحالية.");
            return;
        }
        Navigate(_page);
    }

    private void NavigateClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is string page) Navigate(page);
    }

    private void Navigate(string page)
    {
        _page = page;
        foreach (var child in NavHost.Children.OfType<Button>()) child.Classes.Remove("active");
        var selected = NavHost.Children.OfType<Button>().FirstOrDefault(x => Equals(x.Tag, page));
        selected?.Classes.Add("active");
        PageCaption.Text = PageTitle(page);
        MainContent.Children.Clear();
        _noticeControl = null;
        switch (page)
        {
            case "overview": BuildOverview(); break;
            case "pos": BuildPos(); break;
            case "inventory": BuildInventory(); break;
            case "contacts": BuildContacts(); break;
            case "invoices": BuildInvoices(); break;
            case "purchases": BuildPurchases(); break;
            case "expenses": BuildExpenses(); break;
            case "deals": BuildDeals(); break;
            case "settings": BuildSettings(); break;
        }
        if (!string.IsNullOrWhiteSpace(_notice))
        {
            _noticeControl = NoticeText(_notice);
            MainContent.Children.Insert(0, _noticeControl);
            _notice = "";
        }
    }

    private static string PageTitle(string page) => page switch
    {
        "overview" => "نظرة عامة", "pos" => "نقطة البيع", "inventory" => "المخزون", "contacts" => "العملاء والموردون",
        "invoices" => "الفواتير", "purchases" => "المشتريات", "expenses" => "المصروفات", "deals" => "الفرص", "settings" => "الإعدادات", _ => "ميزان"
    };

    private void BuildOverview()
    {
        if (_snapshot is null) { MainContent.Children.Add(EmptyState("لا توجد بيانات متاحة", "اتصل بالسيرفر ثم أعد المحاولة.", "إعادة الاتصال", async () => { await RefreshSnapshotAsync(); Navigate("overview"); })); return; }
        var activeInvoices = _snapshot.Invoices.Where(x => !x.Returned).ToList();
        var sales = activeInvoices.Sum(x => x.Total);
        var unpaid = activeInvoices.Sum(x => x.Balance);
        var low = _snapshot.Products.Count(x => x.Stock <= x.ReorderLevel);
        var expenses = _snapshot.Expenses.Sum(x => x.Amount);
        MainContent.Children.Add(Header("نظرة عامة", $"ملخص حي من بيانات السيرفر · {_business.Name}"));
        var kpis = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 12 };
        kpis.Children.Add(Kpi("مبيعات الفواتير", Money(sales), "صافي الفواتير غير المرتجعة", Orange));
        kpis.Children.Add(Kpi("المبالغ الآجلة", Money(unpaid), "الرصيد المتبقي من الفواتير", Red)); Grid.SetColumn(kpis.Children[^1], 1);
        kpis.Children.Add(Kpi("منتجات منخفضة", low.ToString(CultureInfo.CurrentCulture), "عند حد إعادة الطلب أو أقل", Orange)); Grid.SetColumn(kpis.Children[^1], 2);
        kpis.Children.Add(Kpi("المصروفات", Money(expenses), "إجمالي المصروفات المسجلة", Ink)); Grid.SetColumn(kpis.Children[^1], 3);
        MainContent.Children.Add(kpis);
        var split = new Grid { ColumnDefinitions = new ColumnDefinitions("1.15*,*"), ColumnSpacing = 18 };
        var chart = Surface(); chart.Child = SalesChart(activeInvoices); split.Children.Add(chart);
        var latest = Surface(); latest.Child = LatestInvoices(activeInvoices); Grid.SetColumn(latest, 1); split.Children.Add(latest);
        MainContent.Children.Add(split);
        var lower = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 18 };
        var lowPanel = Surface(); lowPanel.Child = LowStock(_snapshot.Products.Where(x => x.Stock <= x.ReorderLevel).Take(6)); lower.Children.Add(lowPanel);
        var activity = Surface(); activity.Child = AuditList(_snapshot.Audit.Take(7)); Grid.SetColumn(activity, 1); lower.Children.Add(activity);
        MainContent.Children.Add(lower);
    }

    private Control SalesChart(List<Invoice> invoices)
    {
        var outer = new StackPanel { Spacing = 14 };
        outer.Children.Add(SectionTitle("المبيعات خلال آخر 7 أيام", "قيمة الفواتير الفعلية حسب يوم الإصدار"));
        var days = Enumerable.Range(0, 7).Select(i => DateTimeOffset.Now.Date.AddDays(-6 + i)).ToList();
        var grouped = days.ToDictionary(x => x, x => invoices.Where(i => i.CreatedAt.LocalDateTime.Date == x).Sum(i => i.Total));
        var max = grouped.Values.DefaultIfEmpty(0).Max();
        foreach (var day in days)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("78,*,92"), ColumnSpacing = 10, Margin = T(0, 2) };
            row.Children.Add(new TextBlock { Text = day.ToString("ddd dd", CultureInfo.CurrentCulture), Foreground = Muted, VerticalAlignment = VerticalAlignment.Center });
            var barHost = new Border { Background = Brush("#F0EEEA"), Height = 14, CornerRadius = new CornerRadius(7), VerticalAlignment = VerticalAlignment.Center };
            var ratio = max <= 0 ? 0 : Math.Clamp((double)(grouped[day] / max), 0, 1);
            var barGrid = new Grid { ColumnDefinitions = new ColumnDefinitions($"{ratio.ToString(CultureInfo.InvariantCulture)}*,{(1 - ratio).ToString(CultureInfo.InvariantCulture)}*") };
            barGrid.Children.Add(new Border { Background = OrangeBright, Height = 14, CornerRadius = new CornerRadius(7), HorizontalAlignment = HorizontalAlignment.Stretch });
            barHost.Child = barGrid; Grid.SetColumn(barHost, 1); row.Children.Add(barHost);
            var value = new TextBlock { Text = Money(grouped[day]), Foreground = Ink, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right, FlowDirection = FlowDirection.LeftToRight }; Grid.SetColumn(value, 2); row.Children.Add(value);
            outer.Children.Add(row);
        }
        return outer;
    }

    private Control LatestInvoices(List<Invoice> invoices)
    {
        var outer = new StackPanel { Spacing = 12 }; outer.Children.Add(SectionTitle("آخر الفواتير", "أحدث المستندات غير المرتجعة"));
        if (invoices.Count == 0) return WithEmpty(outer, "لم تصدر فواتير بعد.");
        foreach (var invoice in invoices.OrderByDescending(x => x.CreatedAt).Take(5)) outer.Children.Add(CompactRow(invoice.Number, invoice.CustomerName, Money(invoice.Total), invoice.Balance > 0 ? Red : Green));
        return outer;
    }

    private Control LowStock(IEnumerable<Product> products)
    {
        var outer = new StackPanel { Spacing = 12 }; outer.Children.Add(SectionTitle("تنبيه المخزون", "راجع الكميات التي وصلت إلى حد إعادة الطلب"));
        var list = products.ToList(); if (list.Count == 0) return WithEmpty(outer, "المخزون ضمن الحدود المسجلة.");
        foreach (var p in list) outer.Children.Add(CompactRow(p.Name, $"الحد {p.ReorderLevel:N2}", $"{p.Stock:N2} {p.Unit}", Orange)); return outer;
    }

    private Control AuditList(IEnumerable<AuditEntry> entries)
    {
        var outer = new StackPanel { Spacing = 12 }; outer.Children.Add(SectionTitle("آخر النشاطات", "سجل العمليات الذي أرسله السيرفر"));
        var list = entries.ToList(); if (list.Count == 0) return WithEmpty(outer, "لا توجد نشاطات مسجلة.");
        foreach (var e in list) outer.Children.Add(CompactRow(e.Action, e.Actor, e.CreatedAt.LocalDateTime.ToString("dd/MM HH:mm", CultureInfo.CurrentCulture), Orange)); return outer;
    }

    private void BuildPos()
    {
        if (_snapshot is null) { MainContent.Children.Add(EmptyState("نقطة البيع غير جاهزة", "لا توجد لقطة بيانات من السيرفر.", "إعادة الاتصال", async () => { await RefreshSnapshotAsync(); Navigate("pos"); })); return; }
        MainContent.Children.Add(Header("نقطة البيع", "ابحث بالاسم أو الباركود، ثم راجع السلة قبل إصدار الفاتورة."));
        var split = new Grid { ColumnDefinitions = new ColumnDefinitions("1.15*,*"), ColumnSpacing = 18 };
        var productsPanel = Surface(); var products = new StackPanel { Spacing = 12 }; productsPanel.Child = products;
        var search = Input("", "ابحث بالاسم أو الباركود"); products.Children.Add(search);
        var results = new StackPanel { Spacing = 6 }; products.Children.Add(results);
        var cartPanel = Surface(); split.Children.Add(productsPanel); split.Children.Add(cartPanel); Grid.SetColumn(cartPanel, 1);
        ComboBox? branch = null; ComboBox? customer = null; ComboBox? payment = null; TextBox? paid = null; TextBox? notes = null;
        decimal? previousTotal = null;
        string? branchId = null; string? customerId = null; string paymentMethod = "نقدي"; string? paidText = null; string notesText = "";
        void RenderResults()
        {
            results.Children.Clear();
            var term = (search.Text ?? "").Trim();
            var filtered = _snapshot.Products.Where(p => string.IsNullOrWhiteSpace(term) || p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) || p.Barcode.Contains(term, StringComparison.OrdinalIgnoreCase)).Take(12).ToList();
            if (filtered.Count == 0) { results.Children.Add(EmptyState("لا توجد منتجات مطابقة", "أضف المنتج من المخزون أو عدّل عبارة البحث.", null, null)); return; }
            foreach (var product in filtered)
            {
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = T(0, 2), Background = White };
                var text = new StackPanel { Spacing = 2 }; text.Children.Add(new TextBlock { Text = product.Name, FontWeight = FontWeight.SemiBold }); text.Children.Add(new TextBlock { Text = $"{product.Barcode} · متاح {product.Stock:N2} {product.Unit}", Foreground = Muted, FontSize = 12, FlowDirection = FlowDirection.LeftToRight }); row.Children.Add(text);
                var add = Secondary(product.Stock > 0 ? "إضافة" : "نفد المخزون"); add.IsEnabled = product.Stock > 0; add.Click += (_, _) => { AddToCart(product); RenderResults(); RenderCart(); }; Grid.SetColumn(add, 1); row.Children.Add(add); results.Children.Add(row);
            }
        }
        void RenderCart()
        {
            if (branch is not null) branchId = (branch.SelectedItem as Branch)?.Id;
            if (customer is not null) customerId = (customer.SelectedItem as Customer)?.Id;
            if (payment is not null) paymentMethod = payment.SelectedItem?.ToString() ?? paymentMethod;
            if (paid is not null) paidText = paid.Text;
            var autoPaid = previousTotal is null || (UiBilling.TryParseDecimal(paidText, out var oldPaid) && oldPaid == previousTotal.Value);
            if (notes is not null) notesText = notes.Text ?? notesText;
            var content = new StackPanel { Spacing = 12 }; cartPanel.Child = content; content.Children.Add(SectionTitle("السلة", $"{_cart.Sum(x => x.Quantity):N2} وحدة"));
            if (_cart.Count == 0) { content.Children.Add(EmptyState("السلة فارغة", "اختر منتجاً من القائمة لإضافته إلى الفاتورة.", null, null)); return; }
            foreach (var line in _cart.ToList())
            {
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto"), RowSpacing = 8, ColumnSpacing = 8, Margin = T(0, 2) };
                var info = new StackPanel { Spacing = 1 }; info.Children.Add(new TextBlock { Text = line.Product.Name, FontWeight = FontWeight.SemiBold }); info.Children.Add(new TextBlock { Text = $"{Money(line.Product.SalePrice)} · ضريبة {line.Product.TaxPercent:N2}%", Foreground = Muted, FlowDirection = FlowDirection.LeftToRight, FontSize = 12 }); row.Children.Add(info);
                var qty = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center }; var minus = Ghost("−"); minus.Click += (_, _) => { line.Quantity--; if (line.Quantity <= 0) _cart.Remove(line); RenderCart(); }; qty.Children.Add(new TextBlock { Text = "الكمية", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 }); qty.Children.Add(minus); var quantityBox = Input(line.Quantity.ToString("N2", CultureInfo.CurrentCulture), "الكمية"); quantityBox.Width = 72; quantityBox.FlowDirection = FlowDirection.LeftToRight; quantityBox.LostFocus += (_, _) => { if (!UiBilling.TryParseDecimal(quantityBox.Text, out var value) || value <= 0 || value > line.Product.Stock) { ShowNotice($"كمية {line.Product.Name} يجب أن تكون أكبر من صفر ولا تتجاوز المخزون."); quantityBox.Text = line.Quantity.ToString("N2", CultureInfo.CurrentCulture); return; } line.Quantity = value; RenderCart(); }; qty.Children.Add(quantityBox); var plus = Ghost("+"); plus.Click += (_, _) => { AddToCart(line.Product); RenderCart(); }; qty.Children.Add(plus); Grid.SetColumn(qty, 0); Grid.SetRow(qty, 1); row.Children.Add(qty);
                var discount = Input(line.DiscountPercent.ToString("N2", CultureInfo.CurrentCulture), "% خصم"); discount.Width = 72; discount.FlowDirection = FlowDirection.LeftToRight; discount.LostFocus += (_, _) => { if (!UiBilling.TryParseDecimal(discount.Text, out var value) || value < 0 || value > 100) { ShowNotice("نسبة الخصم يجب أن تكون بين 0 و100."); discount.Text = line.DiscountPercent.ToString("N2", CultureInfo.CurrentCulture); return; } line.DiscountPercent = value; RenderCart(); }; var discountGroup = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 }; discountGroup.Children.Add(new TextBlock { Text = "% خصم", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 }); discountGroup.Children.Add(discount); Grid.SetColumn(discountGroup, 1); Grid.SetRow(discountGroup, 1); row.Children.Add(discountGroup);
                var lineEstimate = UiBilling.Estimate(new[] { new CartDraftLine(line.Product, line.Quantity, line.DiscountPercent) }); var total = new TextBlock { Text = Money(lineEstimate.Total), FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight }; Grid.SetColumn(total, 1); row.Children.Add(total); content.Children.Add(row);
            }
            content.Children.Add(new Border { Height = 1, Background = Border, Margin = T(0, 4) });
            var estimate = UiBilling.Estimate(_cart.Select(x => new CartDraftLine(x.Product, x.Quantity, x.DiscountPercent))); content.Children.Add(TotalRow("المجموع الفرعي", Money(estimate.Subtotal))); content.Children.Add(TotalRow("الخصم", Money(estimate.Discount))); content.Children.Add(TotalRow("الضريبة التقديرية", Money(estimate.Tax))); content.Children.Add(TotalRow("الإجمالي التقديري", Money(estimate.Total)));
            content.Children.Add(Label("الفرع")); branch = new ComboBox { ItemsSource = _snapshot.Branches, DisplayMemberBinding = new Avalonia.Data.Binding("Name"), SelectedIndex = branchId is null ? 0 : _snapshot.Branches.FindIndex(x => x.Id == branchId) }; content.Children.Add(branch);
            content.Children.Add(Label("العميل (اختياري)")); customer = new ComboBox { ItemsSource = _snapshot.Customers, DisplayMemberBinding = new Avalonia.Data.Binding("Name"), SelectedIndex = customerId is null ? -1 : _snapshot.Customers.FindIndex(x => x.Id == customerId) }; content.Children.Add(customer);
            content.Children.Add(Label("طريقة الدفع")); payment = new ComboBox { ItemsSource = new[] { "نقدي", "بطاقة", "تحويل", "آجل" }, SelectedIndex = Array.IndexOf(new[] { "نقدي", "بطاقة", "تحويل", "آجل" }, paymentMethod) }; content.Children.Add(payment);
            if (autoPaid) paidText = estimate.Total.ToString("N2", CultureInfo.CurrentCulture);
            previousTotal = estimate.Total;
            content.Children.Add(Label("المبلغ المدفوع")); paid = Input(paidText ?? estimate.Total.ToString("N2", CultureInfo.CurrentCulture), "0.00"); paid.FlowDirection = FlowDirection.LeftToRight; content.Children.Add(paid);
            content.Children.Add(Label("ملاحظات")); notes = Input(notesText, "ملاحظات الفاتورة"); notes.AcceptsReturn = true; content.Children.Add(notes);
            var save = Primary(_pendingInvoiceRequest is null ? "إصدار الفاتورة" : "إعادة المحاولة بنفس الطلب"); save.IsEnabled = !_readOnly; save.Click += async (_, _) =>
            {
                if (_busy) return;
                if (_cart.Count == 0 || branch.SelectedItem is not Branch selectedBranch) { ShowNotice("أضف منتجاً واختر فرعاً قبل الإصدار."); return; }
                if (_pendingInvoiceRequest is null)
                {
                    if (!UiBilling.TryParseDecimal(paid.Text, out var paidValue) || paidValue < 0) { ShowNotice("المبلغ المدفوع يجب أن يكون رقماً صحيحاً غير سالب."); return; }
                    _pendingInvoiceRequest = new InvoiceRequest(Guid.NewGuid().ToString("N"), selectedBranch.Id, (customer.SelectedItem as Customer)?.Id, _cart.Select(x => new InvoiceLineRequest(x.Product.Id, x.Quantity, x.DiscountPercent)).ToList(), paidValue, payment.SelectedItem?.ToString() ?? "نقدي", notes.Text ?? "");
                }
                Invoice? savedInvoice = null;
                try
                {
                    await RunBusy(save, async () => savedInvoice = await _api.SaveInvoiceAsync(_pendingInvoiceRequest));
                    if (savedInvoice is null) throw new ApiException("استجابة الفاتورة فارغة.");
                    _pendingInvoiceRequest = null; _cart.Clear(); await RefreshSnapshotAsync(); Navigate("pos"); ShowNotice("تم إصدار الفاتورة بنجاح."); await ShowInvoice(savedInvoice);
                }
                catch (Exception ex)
                {
                    if (IsDefiniteRejection(ex)) { _pendingInvoiceRequest = null; save.Content = "إصدار الفاتورة"; }
                    else save.Content = "إعادة المحاولة بنفس الطلب";
                    ShowNotice(ex.Message + (_pendingInvoiceRequest is null ? " يمكنك تصحيح المسودة." : " لم يُحسم الحفظ؛ إعادة المحاولة ترسل الطلب الأصلي دون تغييره."));
                }
            }; content.Children.Add(save);
        }
        search.PropertyChanged += (_, args) => { if (args.Property == TextBox.TextProperty) RenderResults(); }; RenderResults(); RenderCart(); MainContent.Children.Add(split);
    }

    private void AddToCart(Product product)
    {
        if (product.Stock <= 0) return;
        var line = _cart.FirstOrDefault(x => x.Product.Id == product.Id);
        if (line is null) _cart.Add(new CartLine(product, Math.Min(1m, product.Stock)));
        else line.Quantity = Math.Min(product.Stock, line.Quantity + 1m);
    }

    private void BuildInventory()
    {
        if (_snapshot is null) { MainContent.Children.Add(EmptyState("المخزون غير متاح", "اتصل بالسيرفر أولاً.", "إعادة الاتصال", async () => { await RefreshSnapshotAsync(); Navigate("inventory"); })); return; }
        MainContent.Children.Add(Header("المخزون", "الباركود والأسعار والكميات في سجل واحد، مع تعديل المخزون بسبب واضح."));
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; var add = Primary("إضافة منتج"); add.IsEnabled = !_readOnly; add.Click += async (_, _) => await ProductDialog(null); actions.Children.Add(add); MainContent.Children.Add(actions);
        var search = Input("", "ابحث باسم المنتج أو الباركود أو التصنيف"); MainContent.Children.Add(search);
        var table = new StackPanel { Spacing = 0 }; MainContent.Children.Add(Surface(table));
        void Render()
        {
            table.Children.Clear(); table.Children.Add(TableHeader("المنتج", "الباركود", "سعر البيع", "المخزون", "إجراء"));
            var term = (search.Text ?? "").Trim(); var list = _snapshot.Products.Where(p => string.IsNullOrWhiteSpace(term) || p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) || p.Barcode.Contains(term, StringComparison.OrdinalIgnoreCase) || p.Category.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
            if (list.Count == 0) table.Children.Add(EmptyState("لا توجد منتجات", "أضف منتجاً جديداً ليظهر هنا.", null, null));
            foreach (var p in list) table.Children.Add(ProductRow(p, async () => await ProductDialog(p), async () => await StockDialog(p)));
        }
        search.PropertyChanged += (_, args) => { if (args.Property == TextBox.TextProperty) Render(); }; Render();
    }

    private Control ProductRow(Product p, Func<Task> edit, Func<Task> adjust)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("2*,1.3*,1.1*,1.1*,Auto"), Margin = T(0, 2), ColumnSpacing = 10, Background = White };
        row.Children.Add(new TextBlock { Text = p.Name, FontWeight = FontWeight.SemiBold }); var barcode = new TextBlock { Text = p.Barcode, FlowDirection = FlowDirection.LeftToRight, Foreground = Muted }; Grid.SetColumn(barcode, 1); row.Children.Add(barcode);
        var price = new TextBlock { Text = Money(p.SalePrice), FlowDirection = FlowDirection.LeftToRight }; Grid.SetColumn(price, 2); row.Children.Add(price);
        var stock = new TextBlock { Text = $"{p.Stock:N2} {p.Unit}", Foreground = p.Stock <= p.ReorderLevel ? Red : Green, FlowDirection = FlowDirection.LeftToRight }; Grid.SetColumn(stock, 3); row.Children.Add(stock);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 }; var editButton = Ghost("تعديل"); editButton.Click += async (_, _) => await edit(); actions.Children.Add(editButton); var adjustButton = Ghost("تعديل الكمية"); adjustButton.IsEnabled = !_readOnly; adjustButton.Click += async (_, _) => await adjust(); actions.Children.Add(adjustButton); Grid.SetColumn(actions, 4); row.Children.Add(actions);
        return new Border { BorderBrush = Border, BorderThickness = new Thickness(0, 0, 0, 1), Child = row };
    }

    private async Task ProductDialog(Product? current)
    {
        var fields = new Dictionary<string, string> { ["name"] = current?.Name ?? "", ["barcode"] = current?.Barcode ?? "", ["category"] = current?.Category ?? "", ["sale"] = current?.SalePrice.ToString(CultureInfo.CurrentCulture) ?? "", ["cost"] = current?.CostPrice.ToString(CultureInfo.CurrentCulture) ?? "", ["tax"] = current?.TaxPercent.ToString(CultureInfo.CurrentCulture) ?? "0", ["unit"] = current?.Unit ?? "قطعة", ["reorder"] = current?.ReorderLevel.ToString(CultureInfo.CurrentCulture) ?? "5" };
        var labels = new Dictionary<string, string> { ["name"] = "اسم المنتج", ["barcode"] = "الباركود", ["category"] = "التصنيف", ["sale"] = "سعر البيع", ["cost"] = "سعر التكلفة", ["tax"] = "الضريبة %", ["unit"] = "الوحدة", ["reorder"] = "حد إعادة الطلب" };
        var result = await FormDialog(current is null ? "إضافة منتج" : "تعديل منتج", labels, fields);
        if (result is null) return;
        if (string.IsNullOrWhiteSpace(result["name"]) || string.IsNullOrWhiteSpace(result["barcode"])) { ShowNotice("اسم المنتج والباركود مطلوبان."); return; }
        try
        {
            var product = new Product(current?.Id ?? Guid.NewGuid().ToString("N"), result["name"], result["barcode"], result["category"], ParseDecimal(result["sale"]), ParseDecimal(result["cost"]), current?.Stock ?? 0, ParseDecimal(result["reorder"]), ParseDecimal(result["tax"]), result["unit"]);
            await _api.SaveProductAsync(product); await RefreshSnapshotAsync(); Navigate("inventory"); ShowNotice("تم حفظ المنتج.");
        }
        catch (Exception ex) { ShowNotice(ex.Message); }
    }

    private async Task StockDialog(Product product)
    {
        var labels = new Dictionary<string, string> { ["delta"] = "الكمية المضافة أو المصروفة", ["reason"] = "سبب التعديل" };
        var result = await FormDialog($"تعديل مخزون · {product.Name}", labels, new Dictionary<string, string> { ["delta"] = "", ["reason"] = "استلام / تلف / جرد" }); if (result is null) return;
        if (string.IsNullOrWhiteSpace(result["reason"])) { ShowNotice("اكتب سبب التعديل ليظهر في سجل العمليات."); return; }
        try { await _api.AdjustStockAsync(new StockAdjustment(product.Id, ParseDecimal(result["delta"]), result["reason"])); await RefreshSnapshotAsync(); Navigate("inventory"); ShowNotice("تم تعديل المخزون."); } catch (Exception ex) { ShowNotice(ex.Message); }
    }

    private void BuildContacts()
    {
        if (_snapshot is null) { MainContent.Children.Add(EmptyState("جهات الاتصال غير متاحة", "اتصل بالسيرفر أولاً.", "إعادة الاتصال", async () => { await RefreshSnapshotAsync(); Navigate("contacts"); })); return; }
        MainContent.Children.Add(Header("العملاء والموردون", "ملفات بسيطة قابلة للبحث، مرتبطة بالفواتير والمشتريات."));
        var split = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 18 };
        var customerPanel = Surface(); var customerStack = new StackPanel { Spacing = 12 }; customerPanel.Child = customerStack; customerStack.Children.Add(SectionTitle("العملاء", $"{_snapshot.Customers.Count} ملف")); var addC = Primary("إضافة عميل"); addC.IsEnabled = !_readOnly; addC.Click += async (_, _) => await ContactDialog(true, null); customerStack.Children.Add(addC); foreach (var c in _snapshot.Customers) customerStack.Children.Add(CompactActionRow(c.Name, c.Phone, "تعديل", async () => await ContactDialog(true, c))); split.Children.Add(customerPanel);
        var supplierPanel = Surface(); supplierPanel.IsVisible = _api.Role is "manager" or "admin"; var supplierStack = new StackPanel { Spacing = 12 }; supplierPanel.Child = supplierStack; supplierStack.Children.Add(SectionTitle("الموردون", $"{_snapshot.Suppliers.Count} ملف")); var addS = Primary("إضافة مورد"); addS.IsEnabled = !_readOnly && supplierPanel.IsVisible; addS.Click += async (_, _) => await ContactDialog(false, null); supplierStack.Children.Add(addS); foreach (var s in _snapshot.Suppliers) supplierStack.Children.Add(CompactActionRow(s.Name, s.Phone, "تعديل", async () => await ContactDialog(false, s))); Grid.SetColumn(supplierPanel, 1); split.Children.Add(supplierPanel);
        MainContent.Children.Add(split);
    }

    private async Task ContactDialog(bool customer, object? current)
    {
        var c = current as Customer; var s = current as Supplier;
        var labels = new Dictionary<string, string> { ["name"] = "الاسم", ["phone"] = "الهاتف", ["address"] = "العنوان", ["email"] = "البريد الإلكتروني" };
        var values = new Dictionary<string, string> { ["name"] = c?.Name ?? s?.Name ?? "", ["phone"] = c?.Phone ?? s?.Phone ?? "", ["address"] = c?.Address ?? s?.Address ?? "", ["email"] = c?.Email ?? "" };
        var result = await FormDialog(customer ? "إضافة عميل" : "إضافة مورد", labels, values); if (result is null) return;
        try
        {
            if (customer) await _api.SaveCustomerAsync(new Customer(c?.Id ?? Guid.NewGuid().ToString("N"), result["name"], result["phone"], result["email"], result["address"]));
            else await _api.SaveSupplierAsync(new Supplier(s?.Id ?? Guid.NewGuid().ToString("N"), result["name"], result["phone"], result["address"]));
            await RefreshSnapshotAsync(); Navigate("contacts"); ShowNotice(customer ? "تم حفظ العميل." : "تم حفظ المورد.");
        }
        catch (Exception ex) { ShowNotice(ex.Message); }
    }

    private void BuildInvoices()
    {
        if (_snapshot is null) { MainContent.Children.Add(EmptyState("الفواتير غير متاحة", "اتصل بالسيرفر أولاً.", "إعادة الاتصال", async () => { await RefreshSnapshotAsync(); Navigate("invoices"); })); return; }
        MainContent.Children.Add(Header("الفواتير", "المستندات لا تعدل بعد إصدارها؛ يمكن إرجاع الفاتورة بالكامل أو إضافة دفعة."));
        var table = new StackPanel { Spacing = 0 }; MainContent.Children.Add(Surface(table)); table.Children.Add(TableHeader("رقم الفاتورة", "العميل", "الإجمالي", "الرصيد", "إجراء"));
        foreach (var invoice in _snapshot.Invoices.OrderByDescending(x => x.CreatedAt))
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("1.4*,1.5*,1*,1*,Auto"), ColumnSpacing = 8, Margin = T(0, 2), Background = White };
            row.Children.Add(new TextBlock { Text = invoice.Number, FontWeight = FontWeight.SemiBold, FlowDirection = FlowDirection.LeftToRight }); var customer = new TextBlock { Text = invoice.CustomerName }; Grid.SetColumn(customer, 1); row.Children.Add(customer); var total = new TextBlock { Text = Money(invoice.Total), FlowDirection = FlowDirection.LeftToRight }; Grid.SetColumn(total, 2); row.Children.Add(total); var balance = new TextBlock { Text = invoice.Returned ? "مرتجعة" : Money(invoice.Balance), Foreground = invoice.Returned ? Red : (invoice.Balance > 0 ? Red : Green), FlowDirection = FlowDirection.LeftToRight }; Grid.SetColumn(balance, 3); row.Children.Add(balance);
            var acts = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 }; var view = Ghost("عرض / طباعة"); view.Click += async (_, _) => await ShowInvoice(invoice); acts.Children.Add(view); var ret = Ghost("إرجاع كامل"); ret.IsEnabled = !_readOnly && !invoice.Returned; ret.Click += async (_, _) => await ReturnInvoice(invoice); acts.Children.Add(ret); var pay = Ghost("إضافة دفعة"); pay.IsEnabled = !_readOnly && !invoice.Returned && invoice.Balance > 0; pay.Click += async (_, _) => await PaymentDialog(invoice); acts.Children.Add(pay); Grid.SetColumn(acts, 4); row.Children.Add(acts); table.Children.Add(new Border { BorderBrush = Border, BorderThickness = new Thickness(0, 0, 0, 1), Child = row });
        }
        if (_snapshot.Invoices.Count == 0) table.Children.Add(EmptyState("لم تصدر فواتير بعد", "ستظهر الفواتير التي تصدرها نقطة البيع هنا.", "فتح نقطة البيع", () => { Navigate("pos"); return Task.CompletedTask; }));
    }

    private async Task ReturnInvoice(Invoice invoice)
    {
        var ok = await ConfirmDialog("إرجاع الفاتورة؟", $"سيتم إرجاع كامل فاتورة {invoice.Number} مرة واحدة وإعادة الكميات للمخزون."); if (!ok) return;
        try { await _api.ReturnInvoiceAsync(invoice.Id); await RefreshSnapshotAsync(); Navigate("invoices"); ShowNotice("تم إرجاع الفاتورة وإعادة المخزون."); } catch (Exception ex) { ShowNotice(ex.Message); }
    }

    private async Task PaymentDialog(Invoice invoice)
    {
        var result = await FormDialog("إضافة دفعة", new Dictionary<string, string> { ["amount"] = "مبلغ الدفعة" }, new Dictionary<string, string> { ["amount"] = invoice.Balance.ToString(CultureInfo.CurrentCulture) }); if (result is null) return;
        try { await _api.AddPaymentAsync(new PaymentRequest(invoice.Id, ParseDecimal(result["amount"]))); await RefreshSnapshotAsync(); Navigate("invoices"); ShowNotice("تم تسجيل الدفعة."); } catch (Exception ex) { ShowNotice(ex.Message); }
    }

    private async Task ShowInvoice(Invoice invoice)
    {
        var window = new Window { Title = $"فاتورة {invoice.Number}", Width = 720, Height = 760, WindowStartupLocation = WindowStartupLocation.CenterOwner, FlowDirection = FlowDirection.RightToLeft, Background = Canvas };
        var stack = new StackPanel { Spacing = 14, Margin = T(28) }; stack.Children.Add(Header($"فاتورة {invoice.Number}", $"{_business.Name} · {invoice.CreatedAt.LocalDateTime:g}"));
        var html = InvoiceHtml(invoice); var preview = new TextBox { Text = $"{invoice.CustomerName}\n\n" + string.Join("\n", invoice.Lines.Select(x => $"{x.Description}  ·  {x.Quantity:N2}  ·  {Money(x.Total)}")) + $"\n\nالإجمالي: {Money(invoice.Total)}\nالمدفوع: {Money(invoice.Paid)}\nالرصيد: {Money(invoice.Balance)}", IsReadOnly = true, TextWrapping = TextWrapping.Wrap, MinHeight = 380, Background = White, BorderBrush = Border, Padding = T(18) }; stack.Children.Add(preview);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; var print = Primary("فتح للطباعة / حفظ PDF"); print.Click += (_, _) => OpenHtmlForPrint(invoice.Number, html); actions.Children.Add(print); var close = Secondary("إغلاق"); close.Click += (_, _) => window.Close(); actions.Children.Add(close); stack.Children.Add(actions); window.Content = new ScrollViewer { Content = stack }; await window.ShowDialog(this);
    }

    private string InvoiceHtml(Invoice invoice)
        => UiBilling.BuildInvoiceHtml(invoice, _business, _snapshot?.Branches.FirstOrDefault(b => b.Id == invoice.BranchId)?.Name);

    private void OpenHtmlForPrint(string number, string html)
    {
        try { var path = Path.Combine(Path.GetTempPath(), $"mizan-invoice-{number}-{Guid.NewGuid():N}.html"); File.WriteAllText(path, html, Encoding.UTF8); Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true }); ShowNotice("فُتحت الفاتورة في المتصفح. استخدم طباعة المتصفح أو Save as PDF."); }
        catch (Exception ex) { ShowNotice($"تعذر فتح نافذة الطباعة: {ex.Message}"); }
    }

    private void BuildPurchases()
    {
        if (_snapshot is null) { MainContent.Children.Add(EmptyState("المشتريات غير متاحة", "اتصل بالسيرفر أولاً.", "إعادة الاتصال", async () => { await RefreshSnapshotAsync(); Navigate("purchases"); })); return; }
        MainContent.Children.Add(Header("المشتريات", "أنشئ مستند شراء يضيف الكميات للمخزون وفقاً لما يؤكده السيرفر."));
        var panel = Surface(); var form = new StackPanel { Spacing = 12 }; panel.Child = form;
        form.Children.Add(Label("المورد")); var supplier = new ComboBox { ItemsSource = _snapshot.Suppliers, DisplayMemberBinding = new Avalonia.Data.Binding("Name"), SelectedIndex = 0 }; form.Children.Add(supplier);
        form.Children.Add(Label("الفرع")); var branch = new ComboBox { ItemsSource = _snapshot.Branches, DisplayMemberBinding = new Avalonia.Data.Binding("Name"), SelectedIndex = 0 }; form.Children.Add(branch);
        form.Children.Add(SectionTitle("بنود الشراء", "أضف منتجاً وكمية وتكلفة الوحدة."));
        var lineProduct = new ComboBox { ItemsSource = _snapshot.Products, DisplayMemberBinding = new Avalonia.Data.Binding("Name"), SelectedIndex = 0 }; var qty = Input("1", "الكمية"); qty.FlowDirection = FlowDirection.LeftToRight; var cost = Input("0", "تكلفة الوحدة"); cost.FlowDirection = FlowDirection.LeftToRight; var lines = new ObservableCollection<PurchaseLineDraft>();
        var addLine = Secondary("إضافة بند"); var lineList = new StackPanel { Spacing = 5 }; addLine.Click += (_, _) => { if (lineProduct.SelectedItem is Product p) { if (!UiBilling.TryParseDecimal(qty.Text, out var quantity) || quantity <= 0 || !UiBilling.TryParseDecimal(cost.Text, out var unitCost) || unitCost < 0) { ShowNotice("أدخل كمية موجبة وتكلفة غير سالبة."); return; } lines.Add(new PurchaseLineDraft(p, quantity, unitCost)); RenderPurchaseLines(lineList, lines); } }; var lineGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,120,140,Auto"), ColumnSpacing = 8 }; lineGrid.Children.Add(lineProduct); Grid.SetColumn(qty, 1); lineGrid.Children.Add(qty); Grid.SetColumn(cost, 2); lineGrid.Children.Add(cost); Grid.SetColumn(addLine, 3); lineGrid.Children.Add(addLine); form.Children.Add(lineGrid); form.Children.Add(lineList);
        form.Children.Add(Label("المبلغ المدفوع")); var paid = Input("0", "0.00"); paid.FlowDirection = FlowDirection.LeftToRight; form.Children.Add(paid);
        var save = Primary(_pendingPurchaseRequest is null ? "حفظ المشتريات" : "إعادة المحاولة بنفس الطلب"); save.IsEnabled = !_readOnly; save.Click += async (_, _) =>
        {
            if (_busy) return;
            if (supplier.SelectedItem is not Supplier s || branch.SelectedItem is not Branch b || lines.Count == 0) { ShowNotice("اختر المورد والفرع وأضف بنداً واحداً على الأقل."); return; }
            if (_pendingPurchaseRequest is null)
            {
                if (!UiBilling.TryParseDecimal(paid.Text, out var paidValue) || paidValue < 0) { ShowNotice("المبلغ المدفوع يجب أن يكون رقماً صحيحاً غير سالب."); return; }
                _pendingPurchaseRequest = new PurchaseRequest(Guid.NewGuid().ToString("N"), b.Id, s.Id, lines.Select(x => new PurchaseLineRequest(x.Product.Id, x.Quantity, x.UnitCost)).ToList(), paidValue);
            }
            try { await RunBusy(save, async () => await _api.SavePurchaseAsync(_pendingPurchaseRequest)); _pendingPurchaseRequest = null; await RefreshSnapshotAsync(); Navigate("purchases"); ShowNotice("تم حفظ مستند الشراء وتحديث المخزون."); }
            catch (Exception ex)
            {
                if (IsDefiniteRejection(ex)) { _pendingPurchaseRequest = null; save.Content = "حفظ المشتريات"; }
                else save.Content = "إعادة المحاولة بنفس الطلب";
                ShowNotice(ex.Message + (_pendingPurchaseRequest is null ? " يمكنك تصحيح المسودة." : " لم يُحسم الحفظ؛ إعادة المحاولة ترسل الطلب الأصلي دون تغييره."));
            }
        }; form.Children.Add(save); MainContent.Children.Add(panel);
        var recent = Surface(); var rs = new StackPanel { Spacing = 8 }; recent.Child = rs; rs.Children.Add(SectionTitle("آخر المشتريات", "المستندات المسجلة")); foreach (var p in _snapshot.Purchases.OrderByDescending(x => x.CreatedAt).Take(8)) rs.Children.Add(CompactRow(p.Number, p.CreatedAt.LocalDateTime.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture), Money(p.Total), Orange)); MainContent.Children.Add(recent);
    }

    private static void RenderPurchaseLines(StackPanel target, ObservableCollection<PurchaseLineDraft> lines)
    { target.Children.Clear(); foreach (var line in lines) target.Children.Add(CompactRow(line.Product.Name, $"{line.Quantity:N2} {line.Product.Unit} · تكلفة {line.UnitCost:N2}", "جاهز للحفظ", Orange)); }

    private void BuildExpenses()
    {
        if (_snapshot is null) { MainContent.Children.Add(EmptyState("المصروفات غير متاحة", "اتصل بالسيرفر أولاً.", "إعادة الاتصال", async () => { await RefreshSnapshotAsync(); Navigate("expenses"); })); return; }
        MainContent.Children.Add(Header("المصروفات", "سجل المصروفات التشغيلية مع فرع وتصنيف ووصف واضح."));
        var add = Primary("إضافة مصروف"); add.IsEnabled = !_readOnly; add.Click += async (_, _) => await ExpenseDialog(); MainContent.Children.Add(add);
        var table = new StackPanel { Spacing = 0 }; MainContent.Children.Add(Surface(table)); table.Children.Add(TableHeader("التاريخ", "التصنيف", "الوصف", "المبلغ", "الفرع")); foreach (var x in _snapshot.Expenses.OrderByDescending(x => x.CreatedAt)) { var row = new Grid { ColumnDefinitions = new ColumnDefinitions("1.1*,1.1*,2*,1*,1.2*"), Margin = T(0, 2), Background = White }; row.Children.Add(new TextBlock { Text = x.CreatedAt.LocalDateTime.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture) }); var cat = new TextBlock { Text = x.Category }; Grid.SetColumn(cat, 1); row.Children.Add(cat); var desc = new TextBlock { Text = x.Description }; Grid.SetColumn(desc, 2); row.Children.Add(desc); var amount = new TextBlock { Text = Money(x.Amount), FlowDirection = FlowDirection.LeftToRight }; Grid.SetColumn(amount, 3); row.Children.Add(amount); var branch = new TextBlock { Text = _snapshot.Branches.FirstOrDefault(b => b.Id == x.BranchId)?.Name ?? "—" }; Grid.SetColumn(branch, 4); row.Children.Add(branch); table.Children.Add(new Border { BorderBrush = Border, BorderThickness = new Thickness(0, 0, 0, 1), Child = row }); } if (_snapshot.Expenses.Count == 0) table.Children.Add(EmptyState("لا توجد مصروفات", "أضف أول مصروف تشغيلي ليظهر في لوحة المتابعة.", null, null));
    }

    private async Task ExpenseDialog()
    {
        if (_snapshot?.Branches.Count is not > 0) { ShowNotice("أضف فرعاً قبل تسجيل المصروف."); return; }
        var branch = await ChooseRecordDialog("اختر فرع المصروف", _snapshot.Branches);
        if (branch is null) return;
        var labels = new Dictionary<string, string> { ["category"] = "التصنيف", ["description"] = "الوصف", ["amount"] = "المبلغ" }; var result = await FormDialog("إضافة مصروف", labels, new Dictionary<string, string> { ["category"] = "تشغيل", ["description"] = "", ["amount"] = "" }); if (result is null) return;
        try { await _api.SaveExpenseAsync(new Expense(Guid.NewGuid().ToString("N"), branch.Id, result["category"], result["description"], ParseDecimal(result["amount"]), DateTimeOffset.Now)); await RefreshSnapshotAsync(); Navigate("expenses"); ShowNotice("تم حفظ المصروف."); } catch (Exception ex) { ShowNotice(ex.Message); }
    }

    private void BuildDeals()
    {
        if (_snapshot is null) { MainContent.Children.Add(EmptyState("الفرص غير متاحة", "اتصل بالسيرفر أولاً.", "إعادة الاتصال", async () => { await RefreshSnapshotAsync(); Navigate("deals"); })); return; }
        MainContent.Children.Add(Header("الفرص", "تابع العملاء من أول تواصل حتى الفوز أو الفقدان.")); var add = Primary("إضافة فرصة"); add.IsEnabled = !_readOnly; add.Click += async (_, _) => await DealDialog(null); MainContent.Children.Add(add);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*"), ColumnSpacing = 10 }; var stages = new[] { "جديد", "تواصل", "عرض سعر", "مكتسب", "مفقود" };
        for (var i = 0; i < stages.Length; i++) { var stagePanel = Surface(); var stack = new StackPanel { Spacing = 10 }; stagePanel.Child = stack; stack.Children.Add(SectionTitle(stages[i], "")); foreach (var d in _snapshot.Deals.Where(x => x.Stage == stages[i])) { var card = new Border { Background = White, BorderBrush = Border, BorderThickness = new Thickness(1), Padding = T(10), CornerRadius = new CornerRadius(7) }; var cs = new StackPanel { Spacing = 4 }; cs.Children.Add(new TextBlock { Text = d.Title, FontWeight = FontWeight.SemiBold }); cs.Children.Add(new TextBlock { Text = _snapshot.Customers.FirstOrDefault(c => c.Id == d.CustomerId)?.Name ?? "عميل غير معروف", Foreground = Muted, FontSize = 12 }); cs.Children.Add(new TextBlock { Text = Money(d.Value), FlowDirection = FlowDirection.LeftToRight, Foreground = Orange }); var move = Ghost("نقل للمرحلة التالية"); move.IsEnabled = !_readOnly && i < stages.Length - 1; var next = stages[Math.Min(i + 1, stages.Length - 1)]; move.Click += async (_, _) => { try { await _api.SaveDealAsync(d with { Stage = next }); await RefreshSnapshotAsync(); Navigate("deals"); } catch (Exception ex) { ShowNotice(ex.Message); } }; cs.Children.Add(move); card.Child = cs; stack.Children.Add(card); } Grid.SetColumn(stagePanel, i); grid.Children.Add(stagePanel); }
        MainContent.Children.Add(grid);
    }

    private async Task DealDialog(Deal? current)
    {
        if (_snapshot?.Customers.Count is not > 0) { ShowNotice("أضف عميلاً قبل إنشاء فرصة."); return; }
        var customer = await ChooseRecordDialog("اختر عميل الفرصة", _snapshot.Customers);
        if (customer is null) return;
        var labels = new Dictionary<string, string> { ["title"] = "عنوان الفرصة", ["value"] = "القيمة", ["stage"] = "المرحلة: جديد / تواصل / عرض سعر / مكتسب / مفقود", ["notes"] = "ملاحظات" }; var result = await FormDialog("إضافة فرصة", labels, new Dictionary<string, string> { ["title"] = current?.Title ?? "", ["value"] = current?.Value.ToString(CultureInfo.CurrentCulture) ?? "", ["stage"] = current?.Stage ?? "جديد", ["notes"] = current?.Notes ?? "" }); if (result is null) return;
        if (!new[] { "جديد", "تواصل", "عرض سعر", "مكتسب", "مفقود" }.Contains(result["stage"])) { ShowNotice("اختر مرحلة من الأسماء الموضحة."); return; }
        try { await _api.SaveDealAsync(new Deal(current?.Id ?? Guid.NewGuid().ToString("N"), current?.CustomerId ?? customer.Id, result["title"], ParseDecimal(result["value"]), result["stage"], result["notes"])); await RefreshSnapshotAsync(); Navigate("deals"); ShowNotice("تم حفظ الفرصة."); } catch (Exception ex) { ShowNotice(ex.Message); }
    }

    private async void LogoutClick(object? sender, RoutedEventArgs e)
    {
        try { await _api.LogoutAsync(); }
        catch (Exception ex) { ShowNotice($"تم إنهاء الجلسة محلياً؛ تعذر إبلاغ السيرفر: {ex.Message}"); }
        _snapshot = null; _cart.Clear(); _pendingInvoiceRequest = null; _pendingPurchaseRequest = null; ShowLogin("تم تسجيل الخروج.");
    }

    private async void BuildSettings()
    {
        MainContent.Children.Add(Header("الإعدادات", "بيانات المنشأة والاتصال والحسابات والتفعيل والنسخ الاحتياطي."));
        var businessPanel = Surface(); var businessForm = new StackPanel { Spacing = 12 }; businessPanel.Child = businessForm; businessForm.Children.Add(SectionTitle("بيانات المنشأة", "تظهر هذه البيانات في معاينة الفاتورة.")); var name = Input(_business.Name, "اسم المنشأة"); var address = Input(_business.Address, "العنوان"); var phone = Input(_business.Phone, "الهاتف"); var tax = Input(_business.TaxNumber, "الرقم الضريبي"); var currency = Input(_business.Currency, "العملة"); foreach (var pair in new[] { ("اسم المنشأة", name), ("العنوان", address), ("الهاتف", phone), ("الرقم الضريبي", tax), ("العملة", currency) }) { businessForm.Children.Add(Label(pair.Item1)); businessForm.Children.Add(pair.Item2); } var save = Primary("حفظ بيانات المنشأة"); save.IsEnabled = _api.Role == "admin"; save.Click += async (_, _) => { try { await _api.SaveBusinessAsync(new BusinessSettings(name.Text ?? "", address.Text ?? "", phone.Text ?? "", tax.Text ?? "", currency.Text ?? "")); _business = await _api.BusinessAsync(); ShowNotice("تم حفظ بيانات المنشأة."); } catch (Exception ex) { ShowNotice(ex.Message); } }; businessForm.Children.Add(save); MainContent.Children.Add(businessPanel);
        var connection = Surface(); var cs = new StackPanel { Spacing = 12 }; connection.Child = cs; cs.Children.Add(SectionTitle("الاتصال", $"معرف الجهاز: {_api.Config.DeviceId}")); var url = Input(_api.BaseUrl, "عنوان السيرفر"); cs.Children.Add(Label("عنوان السيرفر")); cs.Children.Add(url); var reconnect = Secondary("حفظ العنوان وإعادة الاتصال"); reconnect.Click += async (_, _) => { try { var changed = _api.SetServerUrl(url.Text ?? ""); if (changed) { _snapshot = null; _cart.Clear(); _pendingInvoiceRequest = null; _pendingPurchaseRequest = null; ShowLogin("تم تغيير السيرفر. سجّل الدخول إلى العنوان الجديد."); return; } var status = await _api.StatusAsync(); SetConnection(true, $"متصل · {status.Version}"); ShowNotice("تم الاتصال بالسيرفر."); } catch (Exception ex) { ShowNotice(ex.Message); } }; cs.Children.Add(reconnect); MainContent.Children.Add(connection);
        var branchPanel = Surface();
        var branchStack = new StackPanel { Spacing = 10 }; branchPanel.Child = branchStack; branchStack.Children.Add(SectionTitle("الفروع", "العناوين المتاحة للفواتير والمصروفات."));
        var addBranch = Primary("إضافة فرع"); addBranch.IsEnabled = !_readOnly && string.Equals(_api.Role, "admin", StringComparison.OrdinalIgnoreCase); addBranch.Click += async (_, _) =>
        {
            var result = await FormDialog("إضافة فرع", new Dictionary<string, string> { ["name"] = "اسم الفرع", ["address"] = "العنوان" }, new Dictionary<string, string> { ["name"] = "", ["address"] = "" });
            if (result is null) return;
            try { await _api.SaveBranchAsync(new Branch(Guid.NewGuid().ToString("N"), result["name"], result["address"])); await RefreshSnapshotAsync(); Navigate("settings"); ShowNotice("تم حفظ الفرع."); } catch (Exception ex) { ShowNotice(ex.Message); }
        }; branchStack.Children.Add(addBranch);
        if (_snapshot is not null) foreach (var branch in _snapshot.Branches) branchStack.Children.Add(CompactRow(branch.Name, branch.Address, "متاح", Green));
        MainContent.Children.Add(branchPanel);
        var usersPanel = Surface();
        var usersStack = new StackPanel { Spacing = 10 }; usersPanel.Child = usersStack; usersStack.Children.Add(SectionTitle("المستخدمون", "إدارة حسابات الوصول متاحة لمدير النظام."));
        var addUser = Primary("إضافة مستخدم"); addUser.IsEnabled = string.Equals(_api.Role, "admin", StringComparison.OrdinalIgnoreCase); addUser.Click += async (_, _) =>
        {
            var result = await UserDialog();
            if (result is null) return;
            try { await _api.CreateUserAsync(result); await RefreshSnapshotAsync(); Navigate("settings"); ShowNotice("تم إنشاء المستخدم."); } catch (Exception ex) { ShowNotice(ex.Message); }
        }; usersStack.Children.Add(addUser);
        if (string.Equals(_api.Role, "admin", StringComparison.OrdinalIgnoreCase))
        {
            try { foreach (var user in await _api.UsersAsync()) usersStack.Children.Add(CompactRow(user.Username, user.Role, user.Active ? "نشط" : "موقوف", user.Active ? Green : Red)); }
            catch (Exception ex) { usersStack.Children.Add(ErrorText(ex.Message)); }
        }
        else usersStack.Children.Add(new TextBlock { Text = "تسجيل الدخول كمدير لعرض المستخدمين.", Foreground = Muted, FontSize = 13 });
        MainContent.Children.Add(usersPanel);
        var licensePanel = Surface(); var ls = new StackPanel { Spacing = 10 }; licensePanel.Child = ls; ls.Children.Add(SectionTitle("التفعيل", "التفعيل مرتبط بهوية تثبيت السيرفر ولا يخزن المفتاح في العميل.")); ls.Children.Add(new TextBlock { Text = _license is null ? "لم يتم تحميل حالة التفعيل." : $"العميل: {_license.Customer}\nالحالة: {(_license.Active ? "نشط" : "غير نشط")}\nمعرف التثبيت: {_license.InstallationId}\nالانتهاء: {_license.ExpiresAt?.ToLocalTime().ToString("dd/MM/yyyy", CultureInfo.CurrentCulture) ?? "—"}", Foreground = _license?.Active == true ? Green : Red, TextWrapping = TextWrapping.Wrap }); var key = Input("", "ألصق مفتاح التفعيل هنا"); key.AcceptsReturn = true; ls.Children.Add(key); var activate = Primary("تثبيت المفتاح"); activate.IsEnabled = string.Equals(_api.Role, "admin", StringComparison.OrdinalIgnoreCase); activate.Click += async (_, _) => { try { await _api.ActivateAsync(new ActivationRequest(key.Text ?? "")); _license = await _api.LicenseAsync(); _readOnly = !_explicitDemo && !_license.Active; ShowNotice("تم إرسال المفتاح للسيرفر."); Navigate("settings"); } catch (Exception ex) { ShowNotice(ex.Message); } }; ls.Children.Add(activate); MainContent.Children.Add(licensePanel);
        var backup = Surface(); var bs = new StackPanel { Spacing = 10 }; backup.Child = bs; bs.Children.Add(SectionTitle("نسخة احتياطية", "احفظ ملف النسخة الذي يعيده السيرفر في مكان آمن.")); var backupButton = Secondary("تنزيل نسخة احتياطية"); backupButton.IsEnabled = _api.Role == "admin"; backupButton.Click += async (_, _) => await SaveBackupAsync(); bs.Children.Add(backupButton); MainContent.Children.Add(backup);
    }

    private async Task SaveBackupAsync()
    {
        try { var bytes = await _api.BackupAsync(); var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), $"mizan-backup-{DateTime.Now:yyyyMMdd-HHmm}.bak"); File.WriteAllBytes(path, bytes); ShowNotice($"تم حفظ النسخة الاحتياطية في {path}"); } catch (Exception ex) { ShowNotice(ex.Message); }
    }

    private async Task RunBusy(Button button, Func<Task> action)
    { if (_busy) return; _busy = true; var old = button.Content; button.IsEnabled = false; button.Content = "جار التنفيذ…"; try { await action(); } finally { _busy = false; button.IsEnabled = true; button.Content = old; } }

    private static bool IsDefiniteRejection(Exception error) => error is ApiException api && api.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.UnprocessableEntity;

    private async Task<TRecord?> ChooseRecordDialog<TRecord>(string title, IReadOnlyList<TRecord> records) where TRecord : class
    {
        var window = new Window { Title = title, Width = 460, Height = 280, WindowStartupLocation = WindowStartupLocation.CenterOwner, FlowDirection = FlowDirection.RightToLeft, Background = Canvas };
        var root = new StackPanel { Spacing = 16, Margin = T(24) }; root.Children.Add(Heading2(title));
        var choice = new ComboBox { ItemsSource = records, DisplayMemberBinding = new Avalonia.Data.Binding("Name"), SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch }; root.Children.Add(choice);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var next = Primary("متابعة"); next.Click += (_, _) => window.Close(choice.SelectedItem as TRecord); actions.Children.Add(next);
        var cancel = Secondary("إلغاء"); cancel.Click += (_, _) => window.Close(null); actions.Children.Add(cancel); root.Children.Add(actions);
        window.Content = root; return await window.ShowDialog<TRecord?>(this);
    }

    private async Task<Dictionary<string, string>?> FormDialog(string title, Dictionary<string, string> labels, Dictionary<string, string> values)
    {
        var window = new Window { Title = title, Width = 560, Height = Math.Min(760, 210 + labels.Count * 75), WindowStartupLocation = WindowStartupLocation.CenterOwner, FlowDirection = FlowDirection.RightToLeft, Background = Canvas };
        var root = new StackPanel { Spacing = 10, Margin = T(24) }; root.Children.Add(Heading2(title)); var inputs = new Dictionary<string, TextBox>();
        foreach (var pair in labels) { root.Children.Add(Label(pair.Value)); var input = Input(values.GetValueOrDefault(pair.Key) ?? "", pair.Value); if (pair.Key is "notes" or "address") { input.AcceptsReturn = true; input.MinHeight = 76; } if (pair.Key is "amount" or "value" or "sale" or "cost" or "tax" or "reorder" or "delta") input.FlowDirection = FlowDirection.LeftToRight; inputs[pair.Key] = input; root.Children.Add(input); }
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = T(0, 10, 0, 0) }; var save = Primary("حفظ"); save.Click += (_, _) => window.Close(inputs.ToDictionary(x => x.Key, x => x.Value.Text ?? "")); actions.Children.Add(save); var cancel = Secondary("إلغاء"); cancel.Click += (_, _) => window.Close(null); actions.Children.Add(cancel); root.Children.Add(actions); window.Content = new ScrollViewer { Content = root }; return await window.ShowDialog<Dictionary<string, string>?>(this);
    }

    private async Task<CreateUserRequest?> UserDialog()
    {
        var window = new Window { Title = "إضافة مستخدم", Width = 560, Height = 440, WindowStartupLocation = WindowStartupLocation.CenterOwner, FlowDirection = FlowDirection.RightToLeft, Background = Canvas };
        var root = new StackPanel { Spacing = 10, Margin = T(24) }; root.Children.Add(Heading2("إضافة مستخدم"));
        root.Children.Add(Label("اسم المستخدم")); var username = Input("", "اسم المستخدم"); root.Children.Add(username);
        root.Children.Add(Label("كلمة المرور")); var password = Input("", "كلمة المرور"); password.PasswordChar = '•'; root.Children.Add(password);
        root.Children.Add(Label("الصلاحية")); var role = new ComboBox { ItemsSource = new[] { "admin", "manager", "cashier" }, SelectedIndex = 2 }; root.Children.Add(role);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = T(0, 10, 0, 0) }; var save = Primary("حفظ"); save.Click += (_, _) => window.Close(new CreateUserRequest(username.Text ?? "", password.Text ?? "", role.SelectedItem?.ToString() ?? "cashier")); actions.Children.Add(save); var cancel = Secondary("إلغاء"); cancel.Click += (_, _) => window.Close(null); actions.Children.Add(cancel); root.Children.Add(actions);
        window.Content = root; return await window.ShowDialog<CreateUserRequest?>(this);
    }

    private async Task<bool> ConfirmDialog(string title, string message)
    {
        var window = new Window { Title = title, Width = 460, Height = 230, WindowStartupLocation = WindowStartupLocation.CenterOwner, FlowDirection = FlowDirection.RightToLeft, Background = Canvas }; var root = new StackPanel { Spacing = 18, Margin = T(24) }; root.Children.Add(Heading2(title)); root.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Foreground = Muted }); var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; var yes = Primary("تأكيد الإرجاع"); yes.Click += (_, _) => window.Close(true); actions.Children.Add(yes); var no = Secondary("إلغاء"); no.Click += (_, _) => window.Close(false); actions.Children.Add(no); root.Children.Add(actions); window.Content = root; return await window.ShowDialog<bool>(this);
    }

    private void ShowNotice(string message)
    {
        if (_noticeControl is not null)
        {
            _noticeControl.Text = message;
            return;
        }

        if (MainContent.Children.Count > 0)
        {
            _noticeControl = NoticeText(message);
            MainContent.Children.Insert(0, _noticeControl);
            return;
        }

        _notice = message;
    }

    private Border Surface(Control? child = null) => new() { Background = White, BorderBrush = Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = T(20), Child = child };
    private static TextBlock Label(string text) => new() { Text = text, FontSize = 13, Foreground = Muted, Margin = T(0, 0, 0, 4) };
    private static Control SectionTitle(string title, string subtitle)
    {
        var stack = new StackPanel { Spacing = 2 };
        stack.Children.Add(new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeight.SemiBold, Foreground = Ink });
        if (!string.IsNullOrWhiteSpace(subtitle)) stack.Children.Add(new TextBlock { Text = subtitle, FontSize = 13, Foreground = Muted, TextWrapping = TextWrapping.Wrap });
        return stack;
    }
    private static Control Header(string title, string subtitle)
    {
        var stack = new StackPanel { Spacing = 3 };
        stack.Children.Add(new TextBlock { Text = title, FontSize = 30, FontWeight = FontWeight.SemiBold, Foreground = Ink });
        stack.Children.Add(new TextBlock { Text = subtitle, FontSize = 13, Foreground = Muted, TextWrapping = TextWrapping.Wrap });
        return stack;
    }
    private static TextBlock Heading2(string text) => new() { Text = text, FontSize = 22, FontWeight = FontWeight.SemiBold, Foreground = Ink };
    private static TextBox Input(string text, string watermark) => new() { Text = text, Watermark = watermark };
    private static Button Primary(string text) { var b = new Button { Content = text }; b.Classes.Add("primary"); return b; }
    private static Button Secondary(string text) { var b = new Button { Content = text }; b.Classes.Add("secondary"); return b; }
    private static Button Ghost(string text) { var b = new Button { Content = text, MinHeight = 36, Padding = T(8, 4) }; b.Classes.Add("ghost"); return b; }
    private static TextBlock ErrorText(string text) => new() { Text = text, Foreground = Red, TextWrapping = TextWrapping.Wrap };
    private static TextBlock NoticeText(string text) => new() { Text = text, Foreground = Orange, TextWrapping = TextWrapping.Wrap };
    private static Control WithEmpty(StackPanel outer, string text) { outer.Children.Add(new TextBlock { Text = text, Foreground = Muted, FontSize = 13, Margin = T(0, 8) }); return outer; }
    private static Control EmptyState(string title, string body, string? action, Func<Task>? callback) { var stack = new StackPanel { Spacing = 6, Margin = T(0, 8) }; stack.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.SemiBold }); stack.Children.Add(new TextBlock { Text = body, Foreground = Muted, FontSize = 13, TextWrapping = TextWrapping.Wrap }); if (action is not null && callback is not null) { var button = Secondary(action); button.HorizontalAlignment = HorizontalAlignment.Left; button.Click += async (_, _) => await callback(); stack.Children.Add(button); } return stack; }
    private static Border Kpi(string label, string value, string hint, IBrush accent) { var stack = new StackPanel { Spacing = 7 }; stack.Children.Add(new TextBlock { Text = label, Foreground = Muted, FontSize = 13 }); stack.Children.Add(new TextBlock { Text = value, FontSize = 26, FontWeight = FontWeight.SemiBold, Foreground = Ink, FlowDirection = FlowDirection.LeftToRight }); stack.Children.Add(new TextBlock { Text = hint, Foreground = accent, FontSize = 12, TextWrapping = TextWrapping.Wrap }); return new Border { Background = White, BorderBrush = Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = T(18), Child = stack }; }
    private static Control CompactRow(string title, string subtitle, string trailing, IBrush color) { var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = T(0, 2) }; var text = new StackPanel { Spacing = 1 }; text.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.SemiBold }); text.Children.Add(new TextBlock { Text = subtitle, Foreground = Muted, FontSize = 13 }); row.Children.Add(text); var end = new TextBlock { Text = trailing, Foreground = color, FontWeight = FontWeight.SemiBold, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(end, 1); row.Children.Add(end); return row; }
    private static Control CompactActionRow(string title, string subtitle, string action, Func<Task> callback) { var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = T(0, 2) }; var text = new StackPanel { Spacing = 1 }; text.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.SemiBold }); text.Children.Add(new TextBlock { Text = subtitle, Foreground = Muted, FontSize = 13, FlowDirection = FlowDirection.LeftToRight }); row.Children.Add(text); var button = Ghost(action); button.Click += async (_, _) => await callback(); Grid.SetColumn(button, 1); row.Children.Add(button); return row; }
    private static Control TotalRow(string label, string value) { var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }; row.Children.Add(new TextBlock { Text = label, FontWeight = FontWeight.SemiBold }); var valueText = new TextBlock { Text = value, FontWeight = FontWeight.SemiBold, FlowDirection = FlowDirection.LeftToRight }; Grid.SetColumn(valueText, 1); row.Children.Add(valueText); return row; }
    private static Control TableHeader(params string[] columns) { var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", columns.Select((_, i) => i == 0 ? "2*" : "1*"))), Margin = T(0, 2), Background = Brush("#F0EEEA") }; for (var i = 0; i < columns.Length; i++) { var text = new TextBlock { Text = columns[i], Foreground = Muted, FontSize = 12, FontWeight = FontWeight.SemiBold, Margin = T(12, 10) }; Grid.SetColumn(text, i); grid.Children.Add(text); } return grid; }
    private string Money(decimal value) => $"{value:N2} {_business.Currency}";
    private static decimal ParseDecimal(string? value)
        => UiBilling.TryParseDecimal(value, out var result) ? result : throw new ApiException("القيمة الرقمية غير صالحة.");

    private sealed class CartLine(Product product, decimal quantity) { public Product Product { get; } = product; public decimal Quantity { get; set; } = quantity; public decimal DiscountPercent { get; set; } }
    private sealed record PurchaseLineDraft(Product Product, decimal Quantity, decimal UnitCost);
}
