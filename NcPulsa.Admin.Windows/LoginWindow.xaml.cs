using System.Windows;
namespace NcPulsa.Admin.Windows;
public partial class LoginWindow : Window
{
    public LoginWindow() => InitializeComponent();
    private void Login_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            "Login belum diaktifkan karena API autentikasi NcPulsa belum diintegrasikan.\n\nAkun tidak akan diverifikasi secara lokal.",
            "Server belum terhubung", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}