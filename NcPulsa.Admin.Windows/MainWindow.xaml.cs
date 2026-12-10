using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Win32;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using NcPulsa.Admin.Windows.Services;

namespace NcPulsa.Admin.Windows;

public partial class MainWindow : Window
{
    private readonly NcPulsaApiClient _api;
    private readonly AdminSession _session;
    private const int HistoryPageSize = 50;
    private int _historyOffset;
    private bool _isHistoryLoading;
    private int _cashierHistoryOffset;
    private bool _isCashierHistoryLoading;
    private int _cashierSalesOffset;
    private bool _isCashierSalesLoading;
    private bool _isStaffLoading;
    private bool _isActivityLoading;
    private List<CashierStaffItem> _cashierStaff = new();
    private HashSet<string> _cashierPermissions = new(StringComparer.Ordinal);
    private bool _isCatalogLoading;
    private bool _isShiftLoading;
    private string? _currentCashierShiftId;
    private int _catalogOffset;
    private const int CatalogPageSize = 100;

    public MainWindow(NcPulsaApiClient api, AdminSession session)
    {
        _api = api;
        _session = session;
        InitializeComponent();
        ApplySession();

        // Always dispose the HTTP client when the main window closes, including
        // Alt+F4 or Windows shutdown. The session cookie is memory-only.
        Closed += (_, _) => _api.Dispose();

        Loaded += async (_, _) =>
        {
            if (IsCashierSession())
                await ShowCashierLandingAsync();
            else
                await LoadDashboardAsync();
        };
    }

    private bool IsCashierSession() =>
        string.Equals(_session.Role, "Kasir", StringComparison.OrdinalIgnoreCase);

    private bool IsSuperAdminSession() =>
        string.Equals(_session.Role, "Super Admin", StringComparison.OrdinalIgnoreCase);

    private bool CanReadProductCatalog() =>
        IsSuperAdminSession() || (IsCashierSession() && _cashierPermissions.Contains("cashier.catalog.read"));

    private async Task ShowCashierLandingAsync()
    {
        WindowTitleText.Text = "Memverifikasi akses kasir…";
        SubtitleText.Text = "Memeriksa identitas dan izin langsung ke server NcPulsa.";
        try
        {
            using var response = await _api.GetCashierMeAsync();
            var root = response.RootElement;
            if (!root.TryGetProperty("cashier", out var cashier) ||
                !string.Equals(JsonString(cashier, "id"), _session.Id, StringComparison.Ordinal))
                throw new InvalidOperationException("Identitas kasir dari server tidak cocok dengan sesi login.");

            var permissions = root.TryGetProperty("permissions", out var list) && list.ValueKind == JsonValueKind.Array
                ? list.EnumerateArray().Select(x => x.ToString()).ToHashSet(StringComparer.Ordinal)
                : new HashSet<string>(StringComparer.Ordinal);
            _cashierPermissions = permissions;
            if (!permissions.Contains("cashier.catalog.read"))
                throw new UnauthorizedAccessException("Akun belum memiliki izin cashier.catalog.read.");

            ShowCashierLanding();
            // POS commit and cashier history APIs are not yet deployed/verified.
            // Keep operational navigation closed even if a permission is present.
            TransactionsNavButton.Visibility = Visibility.Collapsed;
            HistoryNavButton.Visibility = Visibility.Collapsed;
            DashboardHistoryButton.Visibility = Visibility.Collapsed;
            ServiceStatusText.Text = "AKSES TERVERIFIKASI";
            ServiceStatusHintText.Text = "Identitas kasir dan izin katalog dikonfirmasi oleh server.";
        }
        catch (Exception ex)
        {
            _cashierPermissions.Clear();
            ProductPicker.IsEnabled = false;
            DestinationInput.IsEnabled = false;
            WindowTitleText.Text = "Akses Kasir Belum Tersedia";
            SubtitleText.Text = "Sesi login tidak cukup untuk membuka modul kasir.";
            TransactionsTodayText.Text = "—";
            RevenueTodayText.Text = "—";
            ServiceStatusText.Text = "AKSES DITOLAK";
            ServiceStatusText.Foreground = new SolidColorBrush(Color.FromRgb(183, 55, 55));
            ServiceStatusHintText.Text = "Tidak ada transaksi yang dapat diproses.";
            DashboardContentPanel.Visibility = Visibility.Visible;
            CashierFormPanel.Visibility = Visibility.Collapsed;
            HistoryPanel.Visibility = Visibility.Collapsed;
            AdminNavigation.Visibility = Visibility.Collapsed;
            IntegrationTitleText.Text = "Verifikasi server gagal";
            IntegrationHintText.Text = ex.Message + " Hubungi administrator untuk memeriksa role dan permission akun.";
            TransactionsNavButton.Visibility = Visibility.Collapsed;
            HistoryNavButton.Visibility = Visibility.Collapsed;
            DashboardHistoryButton.Visibility = Visibility.Collapsed;
            ReceiptNavButton.Visibility = Visibility.Collapsed;
        }
    }

    private void ShowCashierLanding()
    {
        WindowTitleText.Text = "Beranda Kasir";
        SubtitleText.Text = "Akun karyawan — akses transaksi loket sesuai izin server.";
        TransactionsTodayText.Text = "—";
        TransactionsTodayHintText.Text = "Ringkasan penjualan kasir menunggu API khusus.";
        RevenueTodayText.Text = "—";
        RevenueTodayHintText.Text = "Data penjualan kasir belum tersedia.";
        ServiceStatusText.Text = "LOGIN OK";
        ServiceStatusText.Foreground = new SolidColorBrush(Color.FromRgb(22, 130, 93));
        ServiceStatusHintText.Text = "Sesi akun kasir terverifikasi.";
        HistoryNavButton.Visibility = Visibility.Visible;
        ReceiptNavButton.Visibility = Visibility.Collapsed;
        DashboardHistoryButton.Visibility = Visibility.Collapsed;
        IntegrationTitleText.Text = "Akun kasir berhasil masuk";
        IntegrationHintText.Text =
            "Modul transaksi kasir masih menunggu autentikasi perangkat dan backend POS yang telah diuji. Belum ada penjualan yang dikirim, saldo member tidak dipotong, dan provider tidak menerima pesanan.";
    }

    private bool CanAccessAdminFeature(string permission)
    {
        var isSuperAdmin = string.Equals(_session.Role, "Super Admin", StringComparison.OrdinalIgnoreCase);
        if (IsCashierSession() || (!isSuperAdmin && !_session.Permissions.Contains(permission)))
        {
            MessageBox.Show("Akun ini tidak memiliki izin untuk membuka fitur tersebut. Hubungi administrator NcPulsa jika akses diperlukan.",
                "Akses ditolak", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        return true;
    }

    private void ApplySession()
    {
        UserNameText.Text = string.IsNullOrWhiteSpace(_session.DisplayName)
            ? _session.Username : _session.DisplayName;
        RoleText.Text = _session.Role.ToUpperInvariant();
        var isSuperAdmin = string.Equals(_session.Role, "Super Admin", StringComparison.OrdinalIgnoreCase);
        bool HasPermission(string permission) => isSuperAdmin || _session.Permissions.Contains(permission);
        var canViewStaff = !IsCashierSession() && HasPermission("cashiers.manage");
        var canViewActivity = !IsCashierSession() && HasPermission("cashier.audit.read");
        var canViewCashierReports = !IsCashierSession() && HasPermission("cashier.reports.all");
        var canViewMembers = !IsCashierSession() && HasPermission("users.manage");
        var canViewWallet = !IsCashierSession() && HasPermission("wallet.manage");
        var canViewDeposits = !IsCashierSession() && HasPermission("deposits.manage");
        var canViewProducts = !IsCashierSession() && HasPermission("products.manage");
        var canViewProvider = !IsCashierSession() && HasPermission("provider.manage");
        StaffNavButton.Visibility = canViewStaff ? Visibility.Visible : Visibility.Collapsed;
        ActivityNavButton.Visibility = canViewActivity ? Visibility.Visible : Visibility.Collapsed;
        MembersNavButton.Visibility = canViewMembers ? Visibility.Visible : Visibility.Collapsed;
        WalletNavButton.Visibility = canViewWallet ? Visibility.Visible : Visibility.Collapsed;
        DepositsNavButton.Visibility = canViewDeposits ? Visibility.Visible : Visibility.Collapsed;
        ProductsNavButton.Visibility = canViewProducts ? Visibility.Visible : Visibility.Collapsed;
        PricingNavButton.Visibility = canViewProducts ? Visibility.Visible : Visibility.Collapsed;
        ProviderNavButton.Visibility = canViewProvider ? Visibility.Visible : Visibility.Collapsed;
        CashierSalesNavButton.Visibility = canViewCashierReports ? Visibility.Visible : Visibility.Collapsed;
        CashierReportsNavButton.Visibility = canViewCashierReports ? Visibility.Visible : Visibility.Collapsed;
        ReceiptNavButton.Visibility = canViewCashierReports ? Visibility.Visible : Visibility.Collapsed;
        var canViewAdmin = canViewStaff || canViewActivity || canViewCashierReports || canViewMembers || canViewWallet || canViewDeposits || canViewProducts || canViewProvider;
        AdminNavigation.Visibility = canViewAdmin ? Visibility.Visible : Visibility.Collapsed;
        AdminSectionTitle.Visibility = AdminNavigation.Visibility;
        WindowTitleText.Text = isSuperAdmin ? "Dashboard Admin" : "Dashboard";
        SubtitleText.Text = isSuperAdmin
            ? "Pantau operasional NcPulsa dan aktivitas seluruh loket."
            : "Ringkasan operasional sesuai hak akses akun server.";
        IntegrationTitleText.Text = "Koneksi aman ke server pusat";
        IntegrationHintText.Text =
            "Login admin telah diverifikasi oleh server NcPulsa. API kasir sudah disiapkan pada branch pengembangan, tetapi belum diaktifkan di server produksi. Form transaksi tetap terkunci sampai backend diuji, migration ditinjau, dan deployment disetujui. Panel web, APK, Worker, dan database produksi tidak diubah.";
    }

    private void MembersNav_Click(object sender, RoutedEventArgs e)
    {
        if (CanAccessAdminFeature("users.manage")) new AdminManagementWindow(_api, _session, "Kelola Member") { Owner = this }.ShowDialog();
    }

    private void WalletNav_Click(object sender, RoutedEventArgs e)
    {
        if (CanAccessAdminFeature("wallet.manage")) new AdminManagementWindow(_api, _session, "Saldo") { Owner = this }.ShowDialog();
    }

    private void DepositsNav_Click(object sender, RoutedEventArgs e)
    {
        if (CanAccessAdminFeature("deposits.manage")) new AdminManagementWindow(_api, _session, "Konfirmasi Deposit") { Owner = this }.ShowDialog();
    }

    private void ProductsNav_Click(object sender, RoutedEventArgs e)
    {
        if (CanAccessAdminFeature("products.manage")) new AdminManagementWindow(_api, _session, "Produk") { Owner = this }.ShowDialog();
    }

    private void PricingNav_Click(object sender, RoutedEventArgs e)
    {
        if (CanAccessAdminFeature("products.manage")) new AdminManagementWindow(_api, _session, "Harga") { Owner = this }.ShowDialog();
    }

    private void ProviderNav_Click(object sender, RoutedEventArgs e)
    {
        if (CanAccessAdminFeature("provider.manage")) new AdminManagementWindow(_api, _session, "Provider") { Owner = this }.ShowDialog();
    }

    private async Task LoadDashboardAsync()
    {
        try
        {
            using var data = await _api.GetDashboardAsync();
            var root = data.RootElement;
            var transactions = ReadNumber(root, "transactions_today");
            var revenue = ReadNumber(root, "revenue_today");
            TransactionsTodayText.Text = transactions.ToString("N0", CultureInfo.GetCultureInfo("id-ID"));
            TransactionsTodayHintText.Text = $"Sukses {ReadNumber(root, "success_today"):N0} • Pending {ReadNumber(root, "pending_today"):N0}";
            RevenueTodayText.Text = "Rp " + revenue.ToString("N0", CultureInfo.GetCultureInfo("id-ID"));
            RevenueTodayHintText.Text = $"Laba tercatat Rp {ReadNumber(root, "profit_today").ToString("N0", CultureInfo.GetCultureInfo("id-ID"))}";
            ServiceStatusText.Text = "TERHUBUNG";
            ServiceStatusText.Foreground = new SolidColorBrush(Color.FromRgb(22, 130, 93));
            ServiceStatusHintText.Text = $"Produk aktif: {ReadNumber(root, "products"):N0}";
        }
        catch (Exception ex)
        {
            ServiceStatusText.Text = "OFFLINE";
            ServiceStatusText.Foreground = new SolidColorBrush(Color.FromRgb(183, 121, 31));
            ServiceStatusHintText.Text = "Gagal mengambil data server";
            IntegrationHintText.Text = "Login berhasil, tetapi dashboard gagal dimuat: " + ex.Message;
        }
    }

    private void ShowSection(string title, string subtitle, string noticeTitle, string notice)
    {
        // All non-cashier sections leave the transaction form; cashier navigation
        // explicitly opens it after setting the page heading.
        DashboardContentPanel.Visibility = Visibility.Visible;
        CashierFormPanel.Visibility = Visibility.Collapsed;
        HistoryPanel.Visibility = Visibility.Collapsed;
        CashierSalesPanel.Visibility = Visibility.Collapsed;
        CashierReportsPanel.Visibility = Visibility.Collapsed;
        StaffPanel.Visibility = Visibility.Collapsed;
        ActivityPanel.Visibility = Visibility.Collapsed;
        WindowTitleText.Text = title;
        SubtitleText.Text = subtitle;
        IntegrationTitleText.Text = noticeTitle;
        IntegrationHintText.Text = notice;
    }

    private void ShowDashboardContent()
    {
        DashboardContentPanel.Visibility = Visibility.Visible;
        CashierFormPanel.Visibility = Visibility.Collapsed;
    }

    private void DashboardNav_Click(object sender, RoutedEventArgs e)
    {
        ShowDashboardContent();
        ShowSection("Dashboard", "Ringkasan operasional loket NcPulsa",
            "Koneksi server pusat", "Ringkasan ini membaca data dari API admin yang sudah tersedia. Data transaksi loket baru akan dipisahkan setelah API kasir selesai dibuat.");
    }

    private void TransactionsNav_Click(object sender, RoutedEventArgs e)
    {
        OpenCashierForm("Pilih layanan");
    }

    private async void HistoryNav_Click(object sender, RoutedEventArgs e)
    {
        if (IsCashierSession())
        {
            ShowSection("Riwayat Penjualan Kasir", "Riwayat penjualan milik akun kasir ini",
                "Riwayat kasir terpisah", "Data hanya mengambil penjualan milik akun kasir yang sedang login. Tidak mencampur transaksi member dari menu admin.");
            DashboardContentPanel.Visibility = Visibility.Collapsed;
            CashierFormPanel.Visibility = Visibility.Collapsed;
            HistoryPanel.Visibility = Visibility.Visible;
            _cashierHistoryOffset = 0;
            CreatedStatusFilterItem.Visibility = Visibility.Visible;
            QueuedStatusFilterItem.Visibility = Visibility.Visible;
            UnknownStatusFilterItem.Visibility = Visibility.Visible;
            HistoryGrid.Columns[1].Header = "Metode";
            CashierHistoryActions.Visibility = Visibility.Visible;
            await LoadCashierHistoryAsync();
            return;
        }
        CashierHistoryActions.Visibility = Visibility.Collapsed;
        CreatedStatusFilterItem.Visibility = Visibility.Collapsed;
        QueuedStatusFilterItem.Visibility = Visibility.Collapsed;
        UnknownStatusFilterItem.Visibility = Visibility.Collapsed;
        HistoryGrid.Columns[1].Header = "Username";
        ShowSection("Riwayat Transaksi", "Riwayat transaksi member yang sudah tercatat di server",
            "Riwayat transaksi pusat", "Data dibaca dari API transaksi admin yang sudah tersedia. Menu ini hanya melihat transaksi, bukan membuat transaksi baru.");
        DashboardContentPanel.Visibility = Visibility.Collapsed;
        CashierFormPanel.Visibility = Visibility.Collapsed;
        HistoryPanel.Visibility = Visibility.Visible;
        _historyOffset = 0;
        await LoadHistoryAsync();
    }

    private async Task LoadCashierHistoryAsync(int? requestedOffset = null)
    {
        if (_isCashierHistoryLoading) return;
        _isCashierHistoryLoading = true;
        HistoryPreviousButton.IsEnabled = false;
        HistoryNextButton.IsEnabled = false;
        try
        {
            var selected = (HistoryStatusFilter.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Tag?.ToString();
            var page = await _api.GetCashierHistoryPageAsync(selected, Math.Max(0, requestedOffset ?? _cashierHistoryOffset), HistoryPageSize);
            _cashierHistoryOffset = page.Offset;
            HistoryGrid.ItemsSource = page.Items;
            var first = page.Total == 0 ? 0 : page.Offset + 1;
            var last = page.Offset + page.Items.Count;
            HistoryCountText.Text = $"{first:N0}–{last:N0} dari {page.Total:N0} penjualan";
            HistoryPageText.Text = page.PageLabel;
            HistoryPreviousButton.IsEnabled = page.HasPreviousPage;
            HistoryNextButton.IsEnabled = page.HasNextPage;
            UpdateCashierHistoryActions();
        }
        catch (Exception ex)
        {
            HistoryCountText.Text = "Gagal memuat";
            MessageBox.Show("Riwayat penjualan kasir belum dapat dimuat. Pastikan backend kasir sudah tersedia dan akun memiliki izin riwayat.\\n\\n" + ex.Message,
                "NcPulsa", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { _isCashierHistoryLoading = false; }
    }

    private void UpdateCashierHistoryActions()
    {
        if (HistoryGrid.SelectedItem is not CashierHistoryRow sale)
        {
            PrintCashierReceiptButton.IsEnabled = false;
            RecheckCashierSaleButton.IsEnabled = false;
            return;
        }
        PrintCashierReceiptButton.IsEnabled = string.Equals(sale.Status, "success", StringComparison.OrdinalIgnoreCase);
        RecheckCashierSaleButton.IsEnabled = new[] { "queued", "pending", "unknown" }.Contains(sale.Status, StringComparer.OrdinalIgnoreCase);
    }

    private void HistoryGrid_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e) => UpdateCashierHistoryActions();

    private void PrintCashierReceipt_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryGrid.SelectedItem is not CashierHistoryRow sale ||
            !string.Equals(sale.Status, "success", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("Struk hanya tersedia untuk penjualan berstatus sukses.", "NcPulsa", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        new CashierReceiptWindow(sale) { Owner = this }.ShowDialog();
    }

    private async void RecheckCashierSale_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryGrid.SelectedItem is not CashierHistoryRow sale ||
            !new[] { "queued", "pending", "unknown" }.Contains(sale.Status, StringComparer.OrdinalIgnoreCase)) return;
        if (MessageBox.Show("Cek status menggunakan referensi provider yang sama. Tidak membuat order baru. Lanjutkan?",
            "Cek Status Penjualan", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        RecheckCashierSaleButton.IsEnabled = false;
        try
        {
            using var result = await _api.RecheckCashierSaleAsync(sale.Id);
            var message = result.RootElement.TryGetProperty("message", out var m) ? m.ToString() : "Status diperbarui.";
            MessageBox.Show(message, "NcPulsa", MessageBoxButton.OK, MessageBoxImage.Information);
            await LoadCashierHistoryAsync(_cashierHistoryOffset);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Cek status gagal: " + ex.Message, "NcPulsa", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { UpdateCashierHistoryActions(); }
    }

    private async Task LoadHistoryAsync(int? requestedOffset = null)
    {
        if (_isHistoryLoading) return;
        _isHistoryLoading = true;
        HistoryPreviousButton.IsEnabled = false;
        HistoryNextButton.IsEnabled = false;
        var targetOffset = Math.Max(0, requestedOffset ?? _historyOffset);
        try
        {
            var selected = (HistoryStatusFilter.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Tag?.ToString();
            var page = await _api.GetTransactionsPageAsync(selected, targetOffset, HistoryPageSize);
            _historyOffset = page.Offset;
            HistoryGrid.ItemsSource = page.Items;
            var first = page.Total == 0 ? 0 : page.Offset + 1;
            var last = page.Offset + page.Items.Count;
            HistoryCountText.Text = $"{first:N0}–{last:N0} dari {page.Total:N0} transaksi";
            HistoryPageText.Text = page.PageLabel;
            HistoryPreviousButton.IsEnabled = page.HasPreviousPage;
            HistoryNextButton.IsEnabled = page.HasNextPage;
        }
        catch (Exception ex)
        {
            HistoryCountText.Text = "Gagal memuat";
            HistoryPreviousButton.IsEnabled = _historyOffset > 0;
            HistoryNextButton.IsEnabled = false;
            MessageBox.Show("Riwayat transaksi tidak dapat dimuat. Pastikan akun memiliki izin melihat transaksi.\\n\\n" + ex.Message,
                "NcPulsa", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _isHistoryLoading = false;
        }
    }

    private async void RefreshHistory_Click(object sender, RoutedEventArgs e)
    {
        if (IsCashierSession()) await LoadCashierHistoryAsync(0);
        else await LoadHistoryAsync(0);
    }

    private async void HistoryPrevious_Click(object sender, RoutedEventArgs e)
    {
        if (IsCashierSession()) await LoadCashierHistoryAsync(Math.Max(0, _cashierHistoryOffset - HistoryPageSize));
        else await LoadHistoryAsync(Math.Max(0, _historyOffset - HistoryPageSize));
    }

    private async void HistoryNext_Click(object sender, RoutedEventArgs e)
    {
        if (IsCashierSession()) await LoadCashierHistoryAsync(_cashierHistoryOffset + HistoryPageSize);
        else await LoadHistoryAsync(_historyOffset + HistoryPageSize);
    }

    private async void ReceiptNav_Click(object sender, RoutedEventArgs e)
    {
        if (!CanAccessAdminFeature("cashier.reports.all")) return;
        ShowSection("Cetak Struk Kasir", "Pilih penjualan sukses untuk mencetak ulang bukti transaksi",
            "Struk dari data server", "Pilih transaksi berstatus sukses pada daftar. Transaksi pending, unknown, atau gagal tidak dapat dicetak.");
        CashierSalesPanel.Visibility = Visibility.Visible;
        await LoadCashierSalesAsync(0);
    }

    private async void StaffNav_Click(object sender, RoutedEventArgs e)
    {
        if (!CanAccessAdminFeature("cashiers.manage")) return;
        ShowSection("Pengguna / Kasir", "Buat akun, ubah nama, dan atur status akses karyawan",
            "Pengelolaan akun kasir", "Daftar dan perubahan akun menggunakan API khusus. Password tidak dapat dibaca kembali setelah akun dibuat.");
        StaffPanel.Visibility = Visibility.Visible;
        await LoadCashierStaffAsync();
    }

    private async Task LoadCashierStaffAsync()
    {
        if (_isStaffLoading) return;
        _isStaffLoading = true;
        try
        {
            using var data = await _api.GetCashierStaffAsync();
            var root = data.RootElement;
            var rows = new List<CashierStaffItem>();
            if (root.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (var row in items.EnumerateArray())
                    rows.Add(new CashierStaffItem(JsonString(row, "id"), JsonString(row, "display_name"),
                        JsonString(row, "username"), JsonString(row, "email"), JsonString(row, "status"),
                        JsonString(row, "last_login_at"), JsonString(row, "created_at")));
            }
            _cashierStaff = rows;
            CashierStaffGrid.ItemsSource = rows;
            CashierStaffCountText.Text = $"{rows.Count:N0} akun kasir";
            var previous = CashierSalesCashierFilter.SelectedValue?.ToString();
            CashierSalesCashierFilter.ItemsSource = rows;
            if (!string.IsNullOrWhiteSpace(previous))
                CashierSalesCashierFilter.SelectedValue = previous;
        }
        catch (Exception ex)
        {
            CashierStaffCountText.Text = "Gagal memuat daftar kasir.";
            MessageBox.Show("Daftar akun kasir belum dapat dimuat. Pastikan backend pengelolaan kasir sudah tersedia dan akun memiliki izin cashiers.manage.\\n\\n" + ex.Message,
                "NcPulsa", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { _isStaffLoading = false; }
    }

    private async void RefreshCashierStaff_Click(object sender, RoutedEventArgs e) => await LoadCashierStaffAsync();

    private async void CreateCashier_Click(object sender, RoutedEventArgs e)
    {
        var name = NewCashierNameInput.Text.Trim();
        var username = NewCashierUsernameInput.Text.Trim();
        var email = NewCashierEmailInput.Text.Trim();
        var password = NewCashierPasswordInput.Password;
        if (name.Length < 2 || username.Length < 3 || password.Length < 12)
        {
            MessageBox.Show("Isi nama, username minimal 3 karakter, dan password minimal 12 karakter.", "Validasi akun kasir", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (MessageBox.Show($"Buat akun kasir untuk {name} (@{username})?", "Konfirmasi pembuatan akun", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            using var result = await _api.CreateCashierStaffAsync(username, name, email, password);
            NewCashierNameInput.Clear(); NewCashierUsernameInput.Clear(); NewCashierEmailInput.Clear(); NewCashierPasswordInput.Clear();
            MessageBox.Show("Akun kasir berhasil dibuat. Simpan dan sampaikan password sementara secara aman.", "NcPulsa", MessageBoxButton.OK, MessageBoxImage.Information);
            await LoadCashierStaffAsync();
        }
        catch (Exception ex) { MessageBox.Show("Akun kasir tidak berhasil dibuat: " + ex.Message, "NcPulsa", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private async Task ChangeSelectedCashierAsync(string? status = null, string? displayName = null)
    {
        if (CashierStaffGrid.SelectedItem is not CashierStaffItem staff)
        {
            MessageBox.Show("Pilih akun kasir terlebih dahulu.", "NcPulsa", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            using var result = await _api.UpdateCashierStaffAsync(staff.Id, status, displayName);
            await LoadCashierStaffAsync();
            MessageBox.Show("Perubahan akun kasir berhasil disimpan.", "NcPulsa", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show("Perubahan akun kasir gagal: " + ex.Message, "NcPulsa", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private async void ActivateCashier_Click(object sender, RoutedEventArgs e)
    {
        if (CashierStaffGrid.SelectedItem is CashierStaffItem staff &&
            MessageBox.Show($"Aktifkan kembali akun @{staff.Username}?", "Aktifkan Kasir", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            await ChangeSelectedCashierAsync(status: "active");
    }

    private async void DeactivateCashier_Click(object sender, RoutedEventArgs e)
    {
        if (CashierStaffGrid.SelectedItem is CashierStaffItem staff &&
            MessageBox.Show($"Nonaktifkan akun @{staff.Username}? Kasir tidak dapat login setelah status berubah.", "Nonaktifkan Kasir", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            await ChangeSelectedCashierAsync(status: "inactive");
    }

    private async void RenameCashier_Click(object sender, RoutedEventArgs e)
    {
        if (CashierStaffGrid.SelectedItem is not CashierStaffItem staff) return;
        var dialog = new CashierNameDialog(staff.DisplayName) { Owner = this };
        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.NewName) && dialog.NewName.Trim() != staff.DisplayName)
            await ChangeSelectedCashierAsync(displayName: dialog.NewName.Trim());
    }

    private async void ActivityNav_Click(object sender, RoutedEventArgs e)
    {
        if (!CanAccessAdminFeature("cashier.audit.read")) return;
        ShowSection("Aktivitas Karyawan", "Pantau tindakan karyawan yang tercatat di server pusat",
            "Audit log terpusat", "Log dibaca dari server dan tidak dapat diubah dari komputer kasir. Tampilan memuat catatan terbaru yang tersedia.");
        ActivityPanel.Visibility = Visibility.Visible;
        await LoadCashierActivityAsync();
    }

    private async Task LoadCashierActivityAsync()
    {
        if (_isActivityLoading) return;
        _isActivityLoading = true;
        try
        {
            using var data = await _api.GetCashierActivityAsync(100);
            var root = data.RootElement;
            var rows = new List<CashierActivityItem>();
            if (root.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (var row in items.EnumerateArray())
                {
                    var details = row.TryGetProperty("details", out var detailValue) &&
                        detailValue.ValueKind != JsonValueKind.Null
                        ? detailValue.ValueKind == JsonValueKind.String ? detailValue.GetString() ?? "" : detailValue.GetRawText()
                        : "";
                    rows.Add(new CashierActivityItem(
                        JsonString(row, "created_at"), JsonString(row, "admin_name"),
                        JsonString(row, "admin_username"), JsonString(row, "action"),
                        JsonString(row, "entity"), JsonString(row, "entity_id"), details));
                }
            }
            CashierActivityGrid.ItemsSource = rows;
            CashierActivityCountText.Text = $"{rows.Count:N0} aktivitas terbaru";
        }
        catch (Exception ex)
        {
            CashierActivityCountText.Text = "Gagal memuat aktivitas";
            MessageBox.Show("Log aktivitas belum dapat dimuat. Pastikan backend tersedia dan akun memiliki izin cashier.audit.read.\\n\\n" + ex.Message,
                "NcPulsa", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { _isActivityLoading = false; }
    }

    private async void RefreshCashierActivity_Click(object sender, RoutedEventArgs e)
        => await LoadCashierActivityAsync();

    private async void ReportsNav_Click(object sender, RoutedEventArgs e)
    {
        if (!CanAccessAdminFeature("cashier.reports.all")) return;
        ShowSection("Laporan Seluruh Kasir", "Ringkasan penjualan per karyawan dan metode pembayaran",
            "Laporan kasir", "Ringkasan berikut dibaca dari API laporan khusus kasir. Jika backend belum aktif atau izin belum tersedia, halaman akan menampilkan pesan gagal.");
        CashierReportsPanel.Visibility = Visibility.Visible;
        await LoadCashierReportsAsync();
    }

    private async Task LoadCashierReportsAsync()
    {
        ReportTotalText.Text = "Memuat…";
        ReportSuccessText.Text = "Memuat…";
        ReportRevenueText.Text = "Rp —";
        ReportProfitText.Text = "Rp —";
        ReportShiftSummaryText.Text = "Memuat ringkasan shift…";
        ReportCashierList.Text = "Memuat laporan…";
        try
        {
            var from = string.IsNullOrWhiteSpace(CashierReportsFromInput.Text) ? null : CashierReportsFromInput.Text.Trim();
            var to = string.IsNullOrWhiteSpace(CashierReportsToInput.Text) ? null : CashierReportsToInput.Text.Trim();
            using var data = await _api.GetCashierReportsAsync(from, to);
            var root = data.RootElement;
            var totals = root.TryGetProperty("totals", out var t) ? t : default;
            ReportTotalText.Text = JsonNumber(totals, "total").ToString("N0", CultureInfo.GetCultureInfo("id-ID"));
            ReportSuccessText.Text = JsonNumber(totals, "success").ToString("N0", CultureInfo.GetCultureInfo("id-ID"));
            ReportRevenueText.Text = "Rp " + JsonNumber(totals, "revenue").ToString("N0", CultureInfo.GetCultureInfo("id-ID"));
            ReportProfitText.Text = "Rp " + JsonNumber(totals, "profit").ToString("N0", CultureInfo.GetCultureInfo("id-ID"));
            if (root.TryGetProperty("shift_summary", out var shifts))
            {
                ReportShiftSummaryText.Text = $"Shift: {JsonNumber(shifts, "total_shifts"):N0} total • {JsonNumber(shifts, "open_shifts"):N0} aktif • {JsonNumber(shifts, "closed_shifts"):N0} ditutup • {JsonNumber(shifts, "shifts_with_difference"):N0} memiliki selisih • selisih bersih Rp {JsonNumber(shifts, "net_cash_difference"):N0}";
            }
            else
            {
                ReportShiftSummaryText.Text = "Ringkasan shift belum tersedia dari backend.";
            }
            var lines = new List<string>();
            if (root.TryGetProperty("by_cashier", out var staffRows) && staffRows.ValueKind == JsonValueKind.Array)
                foreach (var row in staffRows.EnumerateArray())
                    lines.Add($"{JsonString(row, "display_name")} (@{JsonString(row, "username")})  •  sukses {JsonNumber(row, "success"):N0}  •  omzet Rp {JsonNumber(row, "revenue"):N0}  •  laba Rp {JsonNumber(row, "profit"):N0}");
            ReportCashierList.Text = lines.Count == 0 ? "Belum ada penjualan kasir pada rentang laporan." : string.Join(Environment.NewLine, lines);
        }
        catch (Exception ex)
        {
            ReportTotalText.Text = "—";
            ReportSuccessText.Text = "—";
            ReportRevenueText.Text = "Rp —";
            ReportProfitText.Text = "Rp —";
            ReportShiftSummaryText.Text = "Ringkasan shift gagal dimuat.";
            ReportCashierList.Text = "Laporan belum dapat dimuat: " + ex.Message;
        }
    }

    private async void CashierShiftsDetail_Click(object sender, RoutedEventArgs e)
    {
        if (!CanAccessAdminFeature("cashier.reports.all")) return;
        try
        {
            var from = string.IsNullOrWhiteSpace(CashierReportsFromInput.Text) ? null : CashierReportsFromInput.Text.Trim();
            var to = string.IsNullOrWhiteSpace(CashierReportsToInput.Text) ? null : CashierReportsToInput.Text.Trim();
            using var result = await _api.GetCashierShiftsAsync(from, to, limit: 50);
            var lines = new List<string>();
            if (result.RootElement.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (var shift in items.EnumerateArray())
                {
                    var cashier = JsonString(shift, "cashier_name");
                    var username = JsonString(shift, "cashier_username");
                    var status = JsonString(shift, "status");
                    var opened = JsonString(shift, "opened_at");
                    var opening = JsonNumber(shift, "opening_cash");
                    var expected = shift.TryGetProperty("expected_cash", out var ev) && ev.ValueKind == JsonValueKind.Number ? ev.GetInt64().ToString("N0", CultureInfo.GetCultureInfo("id-ID")) : "—";
                    var counted = shift.TryGetProperty("closing_cash", out var cv) && cv.ValueKind == JsonValueKind.Number ? cv.GetInt64().ToString("N0", CultureInfo.GetCultureInfo("id-ID")) : "—";
                    var difference = shift.TryGetProperty("cash_difference", out var dv) && dv.ValueKind == JsonValueKind.Number ? dv.GetInt64().ToString("N0", CultureInfo.GetCultureInfo("id-ID")) : "—";
                    var sales = JsonNumber(shift, "sales_count");
                    var unresolved = JsonNumber(shift, "unresolved_sales");
                    lines.Add($"{cashier} (@{username}) • {status} • {opened}\nModal Rp {opening:N0} • Seharusnya Rp {expected} • Dihitung Rp {counted} • Selisih Rp {difference}\nPenjualan {sales:N0} • Belum final {unresolved:N0}");
                }
            }
            MessageBox.Show(lines.Count == 0 ? "Tidak ada shift pada rentang tanggal ini." : string.Join("\n\n", lines),
                "Rincian Shift Seluruh Kasir — 50 terbaru", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Rincian shift belum dapat dimuat. " + ex.Message, "Rincian Shift", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void PrintCashierReport_Click(object sender, RoutedEventArgs e)
    {
        if (!CanAccessAdminFeature("cashier.reports.all"))
            return;

        if (ReportTotalText.Text == "—" || ReportTotalText.Text == "Memuat…" ||
            ReportSuccessText.Text == "—" || ReportSuccessText.Text == "Memuat…")
        {
            MessageBox.Show("Muat laporan terlebih dahulu sebelum mencetak.", "Laporan kasir",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new PrintDialog();
        if (dialog.ShowDialog() != true) return;

        try
        {
            var document = new FlowDocument
            {
                PageWidth = dialog.PrintableAreaWidth,
                PageHeight = dialog.PrintableAreaHeight,
                PagePadding = new Thickness(48),
                ColumnWidth = dialog.PrintableAreaWidth - 96,
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 11
            };

            void AddLine(string value, bool bold = false, double size = 11)
            {
                document.Blocks.Add(new Paragraph(new Run(value))
                {
                    Margin = new Thickness(0, 3, 0, 3),
                    FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                    FontSize = size
                });
            }

            AddLine("NcPulsa — LAPORAN PENJUALAN KASIR", true, 18);
            AddLine($"Periode: {CashierReportsFromInput.Text.Trim()} s.d. {CashierReportsToInput.Text.Trim()}");
            AddLine($"Dicetak: {DateTime.Now:dd-MM-yyyy HH:mm:ss}");
            AddLine("------------------------------------------------------------");
            AddLine($"Total order: {ReportTotalText.Text}");
            AddLine($"Transaksi sukses: {ReportSuccessText.Text}");
            AddLine($"Omzet sukses: {ReportRevenueText.Text}");
            AddLine($"Laba sukses: {ReportProfitText.Text}");
            AddLine($"Rekonsiliasi shift: {ReportShiftSummaryText.Text}");
            AddLine(" ");
            AddLine("RINCIAN PER KASIR", true, 13);

            foreach (var line in ReportCashierList.Text.Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries))
                AddLine(line);

            AddLine(" ");
            AddLine("Laporan ini dibuat dari ringkasan server NcPulsa.");
            IDocumentPaginatorSource paginator = document;
            dialog.PrintDocument(paginator.DocumentPaginator, "Laporan Penjualan Kasir NcPulsa");
        }
        catch (Exception ex)
        {
            MessageBox.Show("Laporan gagal dicetak.\n\n" + ex.Message, "Laporan kasir",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void CashierReportsFilter_Click(object sender, RoutedEventArgs e) => await LoadCashierReportsAsync();

    private static long JsonNumber(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.TryGetInt64(out var number) ? number : 0;

    private static string JsonString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value.ToString() : "-";

    private async void CashierSalesNav_Click(object sender, RoutedEventArgs e)
    {
        if (!CanAccessAdminFeature("cashier.reports.all")) return;
        ShowSection("Penjualan Seluruh Kasir", "Pantau transaksi semua loket tanpa mencampur transaksi member",
            "Data POS terpisah", "Daftar ini memakai endpoint penjualan kasir khusus dan izin laporan seluruh kasir.");
        CashierSalesPanel.Visibility = Visibility.Visible;
        if (_session.Role.Equals("Super Admin", StringComparison.OrdinalIgnoreCase) ||
            _session.Permissions.Contains("cashiers.manage"))
            await LoadCashierStaffAsync();
        _cashierSalesOffset = 0;
        await LoadCashierSalesAsync();
    }

    private async Task LoadCashierSalesAsync(int? offset = null)
    {
        if (_isCashierSalesLoading) return;
        _isCashierSalesLoading = true;
        CashierSalesPreviousButton.IsEnabled = false;
        CashierSalesNextButton.IsEnabled = false;
        try
        {
            var from = string.IsNullOrWhiteSpace(CashierSalesFromInput.Text) ? null : CashierSalesFromInput.Text.Trim();
            var to = string.IsNullOrWhiteSpace(CashierSalesToInput.Text) ? null : CashierSalesToInput.Text.Trim();
            var status = (CashierSalesStatusFilter.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Tag?.ToString();
            var cashierId = CashierSalesCashierFilter.SelectedValue?.ToString();
            var page = await _api.GetCashierSalesPageAsync(from, to, status, cashierId, Math.Max(0, offset ?? _cashierSalesOffset), 50);
            _cashierSalesOffset = page.Offset;
            CashierSalesGrid.ItemsSource = page.Items;
            CashierSalesCountText.Text = $"{(page.Total == 0 ? 0 : page.Offset + 1):N0}–{page.Offset + page.Items.Count:N0} dari {page.Total:N0} penjualan";
            CashierSalesPageText.Text = page.PageLabel;
            CashierSalesPreviousButton.IsEnabled = page.HasPreviousPage;
            CashierSalesNextButton.IsEnabled = page.HasNextPage;
        }
        catch (Exception ex)
        {
            CashierSalesCountText.Text = "Gagal memuat";
            MessageBox.Show("Daftar penjualan seluruh kasir belum dapat dimuat. Periksa izin cashier.reports.all dan status backend.\n\n" + ex.Message,
                "NcPulsa", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { _isCashierSalesLoading = false; }
    }

    private async void ExportCashierSales_Click(object sender, RoutedEventArgs e)
    {
        if (!CanAccessAdminFeature("cashier.reports.all") || !ExportCashierSalesButton.IsEnabled)
            return;

        ExportCashierSalesButton.IsEnabled = false;
        ExportCashierSalesButton.Content = "Menyiapkan CSV…";
        const int pageSize = 100;
        const int maximumRows = 20000;
        var from = string.IsNullOrWhiteSpace(CashierSalesFromInput.Text) ? null : CashierSalesFromInput.Text.Trim();
        var to = string.IsNullOrWhiteSpace(CashierSalesToInput.Text) ? null : CashierSalesToInput.Text.Trim();
        var status = (CashierSalesStatusFilter.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Tag?.ToString();
        var cashierId = CashierSalesCashierFilter.SelectedValue?.ToString();

        try
        {
            var firstPage = await _api.GetCashierSalesPageAsync(from, to, status, cashierId, 0, pageSize);
            if (firstPage.Total > maximumRows)
            {
                MessageBox.Show($"Hasil filter berjumlah {firstPage.Total:N0} baris. Maksimal ekspor sekali adalah {maximumRows:N0} baris. Persempit rentang tanggal atau filter kasir.",
                    "Ekspor CSV", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var snapshot = firstPage.Items.ToList();
            for (var offset = firstPage.Items.Count; offset < firstPage.Total; offset += pageSize)
            {
                var page = await _api.GetCashierSalesPageAsync(from, to, status, cashierId, offset, pageSize);
                if (page.Total != firstPage.Total)
                    throw new InvalidOperationException("Data penjualan berubah saat proses ekspor. Ulangi ekspor agar file tidak berisi campuran halaman dari dua kondisi data.");
                if (page.Items.Count == 0)
                    throw new InvalidOperationException("Halaman data berikutnya kosong sebelum seluruh hasil filter terambil. Ekspor dibatalkan agar tidak menghasilkan file parsial.");
                snapshot.AddRange(page.Items);
            }

            if (snapshot.Count != firstPage.Total)
                throw new InvalidOperationException($"Jumlah data yang berhasil diambil ({snapshot.Count:N0}) tidak sama dengan total server ({firstPage.Total:N0}). Ekspor dibatalkan.");

            var uniqueIds = new HashSet<string>(StringComparer.Ordinal);
            if (snapshot.Any(sale => string.IsNullOrWhiteSpace(sale.Id) || !uniqueIds.Add(sale.Id)))
                throw new InvalidOperationException("ID penjualan kosong atau duplikat ditemukan saat paginasi. Ekspor dibatalkan untuk mencegah data ganda.");

            if (snapshot.Count == 0)
            {
                MessageBox.Show("Tidak ada data penjualan pada filter yang dipilih.", "Ekspor CSV",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new SaveFileDialog
            {
                Title = "Simpan seluruh hasil filter penjualan kasir",
                FileName = $"NcPulsa-Penjualan-Kasir-{DateTime.Now:yyyyMMdd-HHmm}.csv",
                DefaultExt = ".csv",
                Filter = "CSV UTF-8 (*.csv)|*.csv",
                AddExtension = true,
                OverwritePrompt = true
            };
            if (dialog.ShowDialog() != true) return;

            var csv = new StringBuilder();
            csv.AppendLine("ID Penjualan,Tanggal,ID Kasir,Nama Kasir,Username,Produk,Tujuan,Metode Pembayaran,Harga Jual,Laba,Status,SN Provider,Referensi Provider");
            foreach (var sale in snapshot)
            {
                var fields = new[]
                {
                    sale.Id, sale.CreatedAt, sale.CashierId, sale.CashierName, sale.CashierUsername,
                    sale.ProductName, sale.Destination, sale.PaymentLabel,
                    sale.SellingPrice.ToString(CultureInfo.InvariantCulture),
                    sale.Profit.ToString(CultureInfo.InvariantCulture), sale.Status,
                    sale.ProviderSerial, sale.ProviderReference
                };
                csv.AppendLine(string.Join(",", fields.Select((field, index) =>
                    index is 8 or 9 ? CsvNumeric(field) : CsvField(field))));
            }

            File.WriteAllText(dialog.FileName, csv.ToString(),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            MessageBox.Show($"Berhasil mengekspor {snapshot.Count:N0} baris sesuai seluruh filter yang dipilih.\n\nFile: {dialog.FileName}",
                "Ekspor CSV", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Ekspor CSV gagal. Periksa koneksi server, izin laporan, lokasi file, dan ruang penyimpanan.\n\n" + ex.Message,
                "Ekspor CSV", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            ExportCashierSalesButton.IsEnabled = true;
            ExportCashierSalesButton.Content = "Ekspor semua hasil CSV";
        }
    }

    private static string CsvNumeric(string value) => "\"" + value + "\"";

    private static string CsvField(string? value)
    {
        var safe = value ?? string.Empty;
        var firstSignificant = safe.TrimStart(' ', '\t', '\r', '\n');
        if ((firstSignificant.Length > 0 && "=+-@".Contains(firstSignificant[0])) ||
            (safe.Length > 0 && (safe[0] == '\t' || safe[0] == '\r' || safe[0] == '\n')))
            safe = "'" + safe;
        return "\"" + safe.Replace("\"", "\"\"") + "\"";
    }

    private void CashierSalesGrid_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        PrintSelectedCashierSaleButton.IsEnabled =
            CashierSalesGrid.SelectedItem is CashierAdminSale sale &&
            string.Equals(sale.Status, "success", StringComparison.OrdinalIgnoreCase);
    }

    private void PrintSelectedCashierSale_Click(object sender, RoutedEventArgs e)
    {
        if (!CanAccessAdminFeature("cashier.reports.all")) return;
        if (CashierSalesGrid.SelectedItem is not CashierAdminSale sale)
        {
            MessageBox.Show("Pilih transaksi kasir terlebih dahulu.", "Cetak Struk", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!string.Equals(sale.Status, "success", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("Struk hanya dapat dicetak untuk transaksi yang sudah sukses.", "Cetak Struk", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var receipt = new CashierHistoryRow(sale.Id, sale.CreatedAt, sale.ProductName, sale.Destination,
            sale.SellingPrice, sale.PaymentMethod, sale.Status, sale.ProviderSerial, sale.ProviderReference, "");
        new CashierReceiptWindow(receipt) { Owner = this }.ShowDialog();
    }

    private async void CashierSalesFilter_Click(object sender, RoutedEventArgs e) => await LoadCashierSalesAsync(0);
    private async void CashierSalesPrevious_Click(object sender, RoutedEventArgs e) => await LoadCashierSalesAsync(Math.Max(0, _cashierSalesOffset - 50));
    private async void CashierSalesNext_Click(object sender, RoutedEventArgs e) => await LoadCashierSalesAsync(_cashierSalesOffset + 50);

    private void OpenCashier_Click(object sender, RoutedEventArgs e)
    {
        var service = (sender as System.Windows.Controls.Button)?.Content?.ToString() ?? "Layanan";
        OpenCashierForm(service);
    }

    private async void OpenCashierForm(string service)
    {
        if (!CanReadProductCatalog())
        {
            MessageBox.Show("Akun ini tidak memiliki izin untuk melihat katalog produk.", "Akses katalog", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        DashboardContentPanel.Visibility = Visibility.Collapsed;
        HistoryPanel.Visibility = Visibility.Collapsed;
        CashierFormPanel.Visibility = Visibility.Visible;
        CashierServiceText.Text = service;
        ShowSection("Katalog Produk", "Pratinjau harga jual dari server — " + service,
            "Mode baca saja", "Daftar produk dan harga hanya dibaca. Input tujuan, pembayaran, pembuatan pesanan, pemotongan saldo, dan pengiriman ke provider tetap dinonaktifkan.");
        DashboardContentPanel.Visibility = Visibility.Collapsed;
        CashierFormPanel.Visibility = Visibility.Visible;
        ProductPicker.IsEnabled = false;
        DestinationInput.IsEnabled = false;
        CashierShiftPanel.Visibility = IsCashierSession() && _cashierPermissions.Contains("cashier.shift.manage")
            ? Visibility.Visible : Visibility.Collapsed;
        await LoadCashierCatalogAsync();
        if (IsCashierSession() && _cashierPermissions.Contains("cashier.shift.manage"))
            await LoadCashierShiftAsync();
    }

    private async Task LoadCashierShiftAsync()
    {
        if (_isShiftLoading || !_cashierPermissions.Contains("cashier.shift.manage")) return;
        _isShiftLoading = true;
        OpenCashierShiftButton.IsEnabled = false;
        CloseCashierShiftButton.IsEnabled = false;
        CashierShiftStatusText.Text = "Memeriksa shift aktif dari server…";
        try
        {
            using var response = await _api.GetCurrentCashierShiftAsync();
            var root = response.RootElement;
            if (root.TryGetProperty("shift", out var shift) && shift.ValueKind == JsonValueKind.Object)
            {
                _currentCashierShiftId = JsonString(shift, "id");
                var openedAt = JsonString(shift, "opened_at");
                var openingCash = shift.TryGetProperty("opening_cash", out var opening) && opening.TryGetInt64(out var amount) ? amount : 0;
                CashierShiftStatusText.Text = $"SHIFT AKTIF • Dibuka {openedAt} • Modal awal Rp {openingCash.ToString("N0", CultureInfo.GetCultureInfo("id-ID"))}";
                OpenCashierShiftButton.IsEnabled = false;
                CashierOpeningCashInput.IsEnabled = false;
                CashierClosingCashInput.IsEnabled = true;
                CloseCashierShiftButton.IsEnabled = true;
            }
            else
            {
                _currentCashierShiftId = null;
                CashierShiftStatusText.Text = "BELUM ADA SHIFT AKTIF • Buka shift sebelum melakukan penjualan.";
                OpenCashierShiftButton.IsEnabled = true;
                CashierOpeningCashInput.IsEnabled = true;
                CashierClosingCashInput.IsEnabled = false;
                CloseCashierShiftButton.IsEnabled = false;
            }
        }
        catch (Exception ex)
        {
            _currentCashierShiftId = null;
            CashierShiftStatusText.Text = "Status shift belum dapat diperiksa: " + ex.Message;
            OpenCashierShiftButton.IsEnabled = false;
            CloseCashierShiftButton.IsEnabled = false;
            CashierOpeningCashInput.IsEnabled = false;
            CashierClosingCashInput.IsEnabled = false;
        }
        finally { _isShiftLoading = false; }
    }

    private async void OpenCashierShift_Click(object sender, RoutedEventArgs e)
    {
        if (!_cashierPermissions.Contains("cashier.shift.manage")) return;
        if (!long.TryParse(CashierOpeningCashInput.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var openingCash) || openingCash < 0)
        {
            MessageBox.Show("Masukkan modal awal berupa angka rupiah bulat tanpa tanda pemisah.", "Buka Shift", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        OpenCashierShiftButton.IsEnabled = false;
        try
        {
            using var result = await _api.OpenCashierShiftAsync(openingCash);
            await LoadCashierShiftAsync();
            MessageBox.Show("Shift kasir berhasil dibuka. Penjualan baru akan dikaitkan ke shift ini.", "Shift Kasir", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            await LoadCashierShiftAsync();
            MessageBox.Show("Shift tidak berhasil dibuka. " + ex.Message, "Shift Kasir", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void CloseCashierShift_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentCashierShiftId)) return;
        if (!long.TryParse(CashierClosingCashInput.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var closingCash) || closingCash < 0)
        {
            MessageBox.Show("Masukkan uang tunai hasil hitung berupa angka rupiah bulat tanpa tanda pemisah.", "Tutup Shift", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var confirm = MessageBox.Show("Tutup shift sekarang? Setelah ditutup, transaksi baru harus menunggu shift berikutnya.", "Konfirmasi Tutup Shift",
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;
        CloseCashierShiftButton.IsEnabled = false;
        try
        {
            using var result = await _api.CloseCashierShiftAsync(_currentCashierShiftId, closingCash);
            if (result.RootElement.TryGetProperty("shift", out var shift))
            {
                var expected = shift.TryGetProperty("expected_cash", out var expectedValue) && expectedValue.TryGetInt64(out var expectedAmount) ? expectedAmount : 0;
                var difference = shift.TryGetProperty("cash_difference", out var differenceValue) && differenceValue.TryGetInt64(out var diffAmount) ? diffAmount : 0;
                MessageBox.Show($"Shift ditutup.\nKas seharusnya: Rp {expected.ToString("N0", CultureInfo.GetCultureInfo("id-ID"))}\nKas dihitung: Rp {closingCash.ToString("N0", CultureInfo.GetCultureInfo("id-ID"))}\nSelisih: Rp {difference.ToString("N0", CultureInfo.GetCultureInfo("id-ID"))}",
                    "Hasil Tutup Shift", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            _currentCashierShiftId = null;
            await LoadCashierShiftAsync();
        }
        catch (Exception ex)
        {
            await LoadCashierShiftAsync();
            MessageBox.Show("Shift belum dapat ditutup. " + ex.Message, "Tutup Shift", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void CashierShiftHistory_Click(object sender, RoutedEventArgs e)
    {
        if (!_cashierPermissions.Contains("cashier.shift.manage")) return;
        try
        {
            using var result = await _api.GetCashierShiftHistoryAsync(30);
            var lines = new List<string>();
            if (result.RootElement.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in items.EnumerateArray())
                {
                    var opened = JsonString(item, "opened_at");
                    var status = JsonString(item, "status");
                    var opening = item.TryGetProperty("opening_cash", out var o) && o.TryGetInt64(out var ov) ? ov : 0;
                    var closing = item.TryGetProperty("closing_cash", out var cl) && cl.ValueKind == JsonValueKind.Number && cl.TryGetInt64(out var cv) ? cv.ToString("N0", CultureInfo.GetCultureInfo("id-ID")) : "—";
                    var diff = item.TryGetProperty("cash_difference", out var d) && d.ValueKind == JsonValueKind.Number && d.TryGetInt64(out var dv) ? dv.ToString("N0", CultureInfo.GetCultureInfo("id-ID")) : "—";
                    lines.Add($"{opened} • {status}\nModal Rp {opening.ToString("N0", CultureInfo.GetCultureInfo("id-ID"))} • Hitung Rp {closing} • Selisih Rp {diff}");
                }
            }
            MessageBox.Show(lines.Count == 0 ? "Belum ada riwayat shift." : string.Join("\n\n", lines),
                "Riwayat Shift Kasir", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Riwayat shift belum dapat dimuat. " + ex.Message, "Riwayat Shift", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async Task LoadCashierCatalogAsync(int? requestedOffset = null)
    {
        if (_isCatalogLoading || !CanReadProductCatalog()) return;
        _isCatalogLoading = true;
        CatalogSearchButton.IsEnabled = false;
        CatalogStatusText.Text = "Memuat katalog produk dari server…";
        try
        {
            var search = string.IsNullOrWhiteSpace(CatalogSearchInput.Text) ? null : CatalogSearchInput.Text.Trim();
            var category = (CatalogCategoryPicker.SelectedItem as CashierCategory)?.Slug;
            var page = await _api.GetCashierCatalogPageAsync(search, category, Math.Max(0, requestedOffset ?? _catalogOffset), CatalogPageSize);
            _catalogOffset = page.Offset;
            ProductPicker.ItemsSource = page.Items;
            ProductPicker.DisplayMemberPath = "DisplayLabel";
            ProductPicker.IsEnabled = true;
            if (page.Categories is { Count: > 0 } categories && CatalogCategoryPicker.Items.Count <= 1)
            {
                CatalogCategoryPicker.ItemsSource = new[] { new CashierCategory("", "Semua kategori") }.Concat(categories).ToList();
                CatalogCategoryPicker.SelectedIndex = 0;
            }
            CatalogPreviousButton.IsEnabled = page.HasPreviousPage;
            CatalogNextButton.IsEnabled = page.HasNextPage;
            CatalogPageText.Text = page.PageLabel;
            CatalogStatusText.Text = page.Total == 0
                ? "Tidak ada produk aktif yang cocok dengan pencarian."
                : $"Menampilkan {page.Offset + 1:N0}–{page.Offset + page.Items.Count:N0} dari {page.Total:N0} produk aktif • hanya pratinjau harga.";
        }
        catch (Exception ex)
        {
            ProductPicker.ItemsSource = null;
            CatalogStatusText.Text = "Katalog gagal dimuat: " + ex.Message;
        }
        finally
        {
            CatalogSearchButton.IsEnabled = true;
            _isCatalogLoading = false;
        }
    }

    private async void CatalogCategory_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (IsLoaded && !_isCatalogLoading && CanReadProductCatalog())
            await LoadCashierCatalogAsync(0);
    }

    private void ProductPicker_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (ProductPicker.SelectedItem is not CashierProduct product)
        {
            CashierPostpaidPanel.Visibility = Visibility.Collapsed;
            CashierPostpaidInquiryButton.IsEnabled = false;
            CashierPostpaidPayButton.IsEnabled = false;
            PostpaidCustomerNameText.Text = "—";
            PostpaidPeriodText.Text = "—";
            PostpaidTariffText.Text = "—";
            PostpaidBillAmountText.Text = "—";
            PostpaidAdminFeeText.Text = "—";
            PostpaidTotalAmountText.Text = "—";
            SelectedProductNameText.Text = "Belum ada produk dipilih";
            SelectedProductPriceText.Text = "Harga jual: —";
            SelectedProductTypeText.Text = "Jenis layanan: —";
            SelectedProductEligibilityText.Text = "Pilih produk untuk melihat status ketersediaannya.";
            return;
        }

        SelectedProductNameText.Text = product.Name;
        SelectedProductPriceText.Text = product.SellingPrice > 0
            ? "Harga jual: " + product.SellingPriceDisplay
            : "Harga jual belum valid";
        SelectedProductTypeText.Text = "Jenis layanan: " + (string.IsNullOrWhiteSpace(product.ProductType) ? "Tidak diketahui" : product.ProductType);
        var isPrepaid = string.Equals(product.ProductType, "prepaid", StringComparison.OrdinalIgnoreCase);
        var isPostpaid = string.Equals(product.ProductType, "postpaid", StringComparison.OrdinalIgnoreCase);
        CashierPostpaidPanel.Visibility = isPostpaid ? Visibility.Visible : Visibility.Collapsed;
        CashierPostpaidInquiryButton.IsEnabled = false;
        CashierPostpaidPayButton.IsEnabled = false;
        SelectedProductEligibilityText.Text = isPrepaid
            ? "Produk prabayar. Ini hanya pratinjau; belum ada penawaran atau transaksi yang dibuat."
            : isPostpaid
                ? "Produk pascabayar dipisahkan dari prabayar. Alur cek tagihan dan rincian sudah disiapkan; aktivasi menunggu autentikasi desktop serta deployment backend yang disetujui."
                : "Jenis layanan ini belum didukung pada alur kasir.";
        SelectedProductEligibilityText.Foreground = isPrepaid || isPostpaid ? System.Windows.Media.Brushes.SeaGreen : System.Windows.Media.Brushes.DarkOrange;
        PostpaidCustomerNameText.Text = "—";
        PostpaidPeriodText.Text = "—";
        PostpaidTariffText.Text = "—";
        PostpaidBillAmountText.Text = "—";
        PostpaidAdminFeeText.Text = "—";
        PostpaidTotalAmountText.Text = "—";
        PostpaidInquiryStatusText.Text = "Belum ada hasil inquiry. Fitur akan aktif setelah autentikasi desktop dan backend disetujui.";
    }

    private async void SearchCatalog_Click(object sender, RoutedEventArgs e)
        => await LoadCashierCatalogAsync(0);

    private async void CatalogPrevious_Click(object sender, RoutedEventArgs e)
        => await LoadCashierCatalogAsync(Math.Max(0, _catalogOffset - CatalogPageSize));

    private async void CatalogNext_Click(object sender, RoutedEventArgs e)
        => await LoadCashierCatalogAsync(_catalogOffset + CatalogPageSize);

    private void CashPaymentRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (CashPaymentDetails is null || WalletPaymentDetails is null) return;
        CashPaymentDetails.Visibility = Visibility.Visible;
        WalletPaymentDetails.Visibility = Visibility.Collapsed;
    }

    private void WalletPaymentRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (CashPaymentDetails is null || WalletPaymentDetails is null) return;
        CashPaymentDetails.Visibility = Visibility.Collapsed;
        WalletPaymentDetails.Visibility = Visibility.Visible;
    }

    private sealed record CashierStaffItem(string Id, string DisplayName, string Username, string Email, string Status, string LastLogin, string CreatedAt);
    private sealed record CashierActivityItem(string CreatedAt, string AdminName, string AdminUsername, string Action, string Entity, string EntityId, string Details);

    private static long ReadNumber(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out var value) && value.TryGetInt64(out var number))
            return number;
        return 0;
    }

    private async void Logout_Click(object sender, RoutedEventArgs e)
    {
        _cashierPermissions.Clear();
        try
        {
            await _api.LogoutAsync();
            _api.Dispose();
            new LoginWindow().Show();
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Logout belum dikonfirmasi server. Periksa koneksi lalu coba lagi.\n\n" + ex.Message,
                "NcPulsa", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
