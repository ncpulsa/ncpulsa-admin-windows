namespace NcPulsa.Admin.Windows;

public enum UserRole { Admin, Cashier }

public partial class MainWindow : System.Windows.Window
{
    public UserRole CurrentRole { get; }
    public string DisplayName { get; }

    public MainWindow(UserRole role, string displayName)
    {
        CurrentRole = role;
        DisplayName = displayName;
        InitializeComponent();
        ApplyRole();
    }

    private void ApplyRole()
    {
        UserNameText.Text = DisplayName;
        RoleText.Text = CurrentRole == UserRole.Admin ? "ADMIN UTAMA" : "KASIR";
        AdminNavigation.Visibility = CurrentRole == UserRole.Admin
            ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        AdminSectionTitle.Visibility = AdminNavigation.Visibility;
        WindowTitleText.Text = CurrentRole == UserRole.Admin
            ? "Dashboard Admin" : "Dashboard Kasir";
        SubtitleText.Text = CurrentRole == UserRole.Admin
            ? "Pantau operasional dan aktivitas seluruh loket."
            : "Akses transaksi dan riwayat milik Anda.";
    }
}