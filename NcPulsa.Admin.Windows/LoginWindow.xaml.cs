using System.Windows;
using NcPulsa.Admin.Windows.Services;

namespace NcPulsa.Admin.Windows;

public partial class LoginWindow : Window
{
    private NcPulsaApiClient? _api = new();

    public LoginWindow()
    {
        InitializeComponent();
        Loaded += RestoreSession_OnLoaded;
        Closed += (_, _) => _api?.Dispose();
    }

    private async void RestoreSession_OnLoaded(object sender, RoutedEventArgs e)
    {
        LoginButton.IsEnabled = false;
        LoginButton.Content = "Memeriksa sesi...";
        try
        {
            var session = await _api!.TryRestoreSessionAsync();
            if (session is not null)
                OpenMainWindow(session);
        }
        catch
        {
            // An expired/revoked session is discarded by the API client.
            // Keep the login form available so the user can sign in again.
        }
        finally
        {
            if (_api is not null)
            {
                LoginButton.IsEnabled = true;
                LoginButton.Content = "Masuk";
            }
        }
    }

    private async void Login_Click(object sender, RoutedEventArgs e)
    {
        var username = UsernameBox.Text.Trim();
        var password = PasswordBox.Password;
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            MessageBox.Show("Username dan password wajib diisi.", "NcPulsa", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        LoginButton.IsEnabled = false;
        LoginButton.Content = "Menghubungkan...";
        try
        {
            var session = await _api!.LoginAsync(username, password);
            OpenMainWindow(session);
        }
        catch (Exception ex)
        {
            PasswordBox.Clear();
            MessageBox.Show(ex.Message, "Login NcPulsa gagal", MessageBoxButton.OK, MessageBoxImage.Error);
            PasswordBox.Focus();
        }
        finally
        {
            if (_api is not null)
            {
                LoginButton.IsEnabled = true;
                LoginButton.Content = "Masuk";
            }
        }
    }

    private void OpenMainWindow(AdminSession session)
    {
        var api = _api ?? throw new InvalidOperationException("Koneksi login sudah ditutup.");
        _api = null; // MainWindow now owns the authenticated client.
        var window = new MainWindow(api, session);
        window.Show();
        Close();
    }
}
