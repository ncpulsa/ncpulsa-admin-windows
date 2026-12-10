using System.Windows;
using NcPulsa.Admin.Windows.Services;

namespace NcPulsa.Admin.Windows;

public partial class LoginWindow : Window
{
    private bool _restoreAttempted;

    public LoginWindow()
    {
        InitializeComponent();
        LoginButton.IsEnabled = false;
        LoginButton.Content = "Memeriksa sesi...";
        Loaded += RestoreSession_OnLoaded;
    }

    private async void RestoreSession_OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_restoreAttempted) return;
        _restoreAttempted = true;

        NcPulsaApiClient? api = new();
        try
        {
            var session = await api.TryRestoreSessionAsync();
            if (session is not null)
            {
                var window = new MainWindow(api, session);
                api = null; // MainWindow owns the authenticated client.
                window.Show();
                Close();
                return;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Sesi tersimpan belum dapat diverifikasi. Silakan masuk kembali jika sesi server sudah berakhir atau koneksi terputus.\n\n" + ex.Message,
                "Memulihkan sesi NcPulsa", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        finally
        {
            api?.Dispose();
            if (IsLoaded)
            {
                LoginButton.IsEnabled = true;
                LoginButton.Content = "Masuk ke Server";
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
        NcPulsaApiClient? api = new();
        try
        {
            var session = await api.LoginAsync(username, password);
            var window = new MainWindow(api, session);
            api = null; // MainWindow now owns the authenticated client.
            window.Show();
            Close();
        }
        catch (Exception ex)
        {
            api?.Dispose();
            PasswordBox.Clear();
            MessageBox.Show(ex.Message, "Login NcPulsa gagal", MessageBoxButton.OK, MessageBoxImage.Error);
            PasswordBox.Focus();
        }
        finally
        {
            LoginButton.IsEnabled = true;
            LoginButton.Content = "Masuk ke Server";
        }
    }
}
