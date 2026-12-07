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

    public MainWindow(NcPulsaApiClient api, AdminSession session)
    {
        _api = api;
        _session = session;
        InitializeComponent();
        ApplySession();
        Loaded += async (_, _) => await LoadDashboardAsync();
    }

    private void ApplySession()
    {
        UserNameText.Text = string.IsNullOrWhiteSpace(_session.DisplayName)
            ? _session.Username : _session.DisplayName;
        RoleText.Text = _session.Role.ToUpperInvariant();
        var isSuperAdmin = string.Equals(_session.Role, "Super Admin", StringComparison.OrdinalIgnoreCase);
        AdminNavigation.Visibility = isSuperAdmin ? Visibility.Visible : Visibility.Collapsed;
        AdminSectionTitle.Visibility = AdminNavigation.Visibility;
        WindowTitleText.Text = isSuperAdmin ? "Dashboard Admin" : "Dashboard";
        SubtitleText.Text = isSuperAdmin
            ? "Pantau operasional NcPulsa dan aktivitas seluruh loket."
            : "Ringkasan operasional sesuai hak akses akun server.";
        IntegrationTitleText.Text = "Koneksi aman ke server pusat";
        IntegrationHintText.Text =
            "Login admin telah diverifikasi oleh server NcPulsa. Menu penjualan kasir belum diaktifkan: backend saat ini belum memiliki endpoint transaksi khusus kasir. Panel web, APK, Worker, dan database produksi tidak diubah.";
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

    private static long ReadNumber(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out var value) && value.TryGetInt64(out var number))
            return number;
        return 0;
    }

    private async void Logout_Click(object sender, RoutedEventArgs e)
    {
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
