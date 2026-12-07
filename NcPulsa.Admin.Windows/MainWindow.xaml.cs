using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using NcPulsa.Admin.Windows.Services;

namespace NcPulsa.Admin.Windows;

public partial class MainWindow : Window
{
    private readonly NcPulsaApiClient _api;
    private readonly AdminSession _session;
    private readonly bool _isDemo;
    private const int HistoryPageSize = 50;
    private int _historyOffset;
    private bool _isHistoryLoading;
    private int _cashierHistoryOffset;
    private bool _isCashierHistoryLoading;

    public MainWindow(NcPulsaApiClient api, AdminSession session, bool isDemo = false)
    {
        _api = api;
        _session = session;
        _isDemo = isDemo;
        InitializeComponent();
        ApplySession();
        Loaded += async (_, _) =>
        {
            if (IsCashierSession())
                ShowCashierLanding();
            else
                await LoadDashboardAsync();
        };
    }

    private bool IsCashierSession() =>
        string.Equals(_session.Role, "Kasir", StringComparison.OrdinalIgnoreCase);

    private void ShowCashierLanding()
    {
        WindowTitleText.Text = _isDemo ? "DEMO — Beranda Kasir" : "Beranda Kasir";
        SubtitleText.Text = _isDemo ? "Mode simulasi lokal — tidak terhubung ke server." : "Akun karyawan — akses transaksi loket sesuai izin server.";
        TransactionsTodayText.Text = "—";
        TransactionsTodayHintText.Text = "Ringkasan penjualan kasir menunggu API khusus.";
        RevenueTodayText.Text = "—";
        RevenueTodayHintText.Text = "Data penjualan kasir belum tersedia.";
        ServiceStatusText.Text = _isDemo ? "MODE DEMO" : "LOGIN OK";
        ServiceStatusText.Foreground = new SolidColorBrush(Color.FromRgb(22, 130, 93));
        ServiceStatusHintText.Text = _isDemo ? "Offline • tidak ada data atau transaksi sungguhan." : "Sesi akun kasir terverifikasi.";
        HistoryNavButton.Visibility = _isDemo ? Visibility.Collapsed : Visibility.Visible;
        ReceiptNavButton.Visibility = Visibility.Collapsed;
        DashboardHistoryButton.Visibility = Visibility.Collapsed;
        IntegrationTitleText.Text = _isDemo ? "Mode Demo aktif — aman untuk uji tampilan" : "Akun kasir berhasil masuk";
        IntegrationHintText.Text = _isDemo
            ? "Anda sedang memakai akun simulasi lokal. Tombol dan form dapat dilihat, tetapi katalog, input transaksi, pembayaran, dan proses penjualan tetap nonaktif. Tidak ada koneksi server, pemotongan saldo, atau pesanan provider."
            : "Modul transaksi kasir masih dalam pengembangan. Belum ada penjualan yang dikirim, saldo member tidak dipotong, dan halaman admin tidak dibuka.";
    }

    private void ApplySession()
    {
        UserNameText.Text = string.IsNullOrWhiteSpace(_session.DisplayName)
            ? _session.Username : _session.DisplayName;
        RoleText.Text = _session.Role.ToUpperInvariant();
        var isSuperAdmin = string.Equals(_session.Role, "Super Admin", StringComparison.OrdinalIgnoreCase);
        var canViewAdmin = !IsCashierSession() && (isSuperAdmin || _session.Permissions.Any(p => p is "users.manage" or "reports.read" or "settings.manage"));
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
        if (_isCashierHistoryLoading || _isDemo) return;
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

    private void ReceiptNav_Click(object sender, RoutedEventArgs e)
    {
        ShowSection("Cetak Struk", "Cetak ulang bukti transaksi loket",
            "Cetak struk belum diaktifkan", "Fitur cetak akan mengambil data transaksi yang sudah tersimpan di server. Tidak ada struk palsu atau transaksi contoh yang dicetak.");
    }

    private void StaffNav_Click(object sender, RoutedEventArgs e)
    {
        ShowSection("Pengguna / Kasir", "Kelola akun karyawan dan status akses",
            "Menunggu API pengelolaan kasir", "Admin nantinya dapat membuat akun kasir, mengatur hak akses, dan menonaktifkan akun. Pengelolaan role dan akun Kasir sudah disiapkan di branch backend; belum aktif di server produksi.");
    }

    private void ActivityNav_Click(object sender, RoutedEventArgs e)
    {
        ShowSection("Aktivitas Karyawan", "Pantau login, logout, dan aktivitas loket",
            "Menunggu audit log kasir", "Aktivitas akan dicatat oleh server agar tidak dapat dimanipulasi dari komputer kasir. Endpoint aktivitas kasir sudah disiapkan di branch backend; belum aktif di server produksi.");
    }

    private void ReportsNav_Click(object sender, RoutedEventArgs e)
    {
        ShowSection("Laporan Seluruh Kasir", "Ringkasan penjualan per karyawan dan metode pembayaran",
            "Menunggu laporan kasir", "Laporan backend kasir sudah disiapkan di branch pengembangan. Data belum ditampilkan sampai pengujian dan aktivasi produksi disetujui.");
    }

    private void OpenCashier_Click(object sender, RoutedEventArgs e)
    {
        var service = (sender as System.Windows.Controls.Button)?.Content?.ToString() ?? "Layanan";
        OpenCashierForm(service);
    }

    private void OpenCashierForm(string service)
    {
        DashboardContentPanel.Visibility = Visibility.Collapsed;
        HistoryPanel.Visibility = Visibility.Collapsed;
        CashierFormPanel.Visibility = Visibility.Visible;
        CashierServiceText.Text = service;
        ShowSection("Transaksi Baru", "Form loket — " + service,
            "Mode rancangan, belum terhubung", "Pilihan Tunai dan Saldo Member sudah direncanakan. Kontrol input dan proses tetap terkunci sampai API kasir selesai diuji dan tersedia di server produksi.");
        DashboardContentPanel.Visibility = Visibility.Collapsed;
        CashierFormPanel.Visibility = Visibility.Visible;
    }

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

    private static long ReadNumber(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out var value) && value.TryGetInt64(out var number))
            return number;
        return 0;
    }

    private async void Logout_Click(object sender, RoutedEventArgs e)
    {
        if (_isDemo)
        {
            _api.Dispose();
            new LoginWindow().Show();
            Close();
            return;
        }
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
