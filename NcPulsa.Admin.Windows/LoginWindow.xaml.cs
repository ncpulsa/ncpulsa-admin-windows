using System.Windows;
using NcPulsa.Admin.Windows.Services;

namespace NcPulsa.Admin.Windows;

public partial class LoginWindow : Window
{
    public LoginWindow() => InitializeComponent();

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
            api = null; // MainWindow now owns the authenticated client and its in-memory cookie.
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
            LoginButton.Content = "Masuk";
        }
    }
}
