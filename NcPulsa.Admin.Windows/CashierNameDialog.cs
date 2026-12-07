using System.Windows;
using System.Windows.Controls;

namespace NcPulsa.Admin.Windows;

public sealed class CashierNameDialog : Window
{
    private readonly TextBox _nameInput;
    public string NewName => _nameInput.Text;

    public CashierNameDialog(string currentName)
    {
        Title = "Ubah Nama Kasir";
        Width = 420;
        Height = 190;
        MinWidth = 360;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        Background = System.Windows.Media.Brushes.White;

        var root = new StackPanel { Margin = new Thickness(20) };
        root.Children.Add(new TextBlock
        {
            Text = "Nama tampilan kasir",
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 8)
        });
        _nameInput = new TextBox
        {
            Text = currentName,
            Height = 36,
            Padding = new Thickness(8),
            MaxLength = 80
        };
        root.Children.Add(_nameInput);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 18, 0, 0)
        };
        var cancel = new Button { Content = "Batal", MinWidth = 86, Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(0, 0, 8, 0) };
        cancel.Click += (_, _) => { DialogResult = false; };
        var save = new Button { Content = "Simpan", MinWidth = 86, Padding = new Thickness(12, 7, 12, 7), Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(23, 162, 184)), Foreground = System.Windows.Media.Brushes.White };
        save.Click += (_, _) =>
        {
            if (_nameInput.Text.Trim().Length < 2)
            {
                MessageBox.Show(this, "Nama kasir minimal 2 karakter.", "Validasi", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            DialogResult = true;
        };
        actions.Children.Add(cancel);
        actions.Children.Add(save);
        root.Children.Add(actions);
        Content = root;
        Loaded += (_, _) => { _nameInput.Focus(); _nameInput.SelectAll(); };
    }
}
