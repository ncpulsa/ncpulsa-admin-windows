using System.Data;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NcPulsa.Admin.Windows.Services;

namespace NcPulsa.Admin.Windows;

public sealed class AdminManagementWindow : Window
{
    private readonly NcPulsaApiClient _api;
    private readonly AdminSession _session;
    private readonly string _module;
    private readonly DataGrid _grid = new();
    private readonly TextBox _search = new();
    private readonly TextBlock _status = new();
    private readonly StackPanel _actions = new();
    private bool _loading;

    public AdminManagementWindow(NcPulsaApiClient api, AdminSession session, string module)
    {
        _api = api;
        _session = session;
        _module = module;
        Title = "NcPulsa Admin — " + module;
        Width = 1120;
        Height = 720;
        MinWidth = 900;
        MinHeight = 580;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(243, 246, 249));
        FontFamily = new FontFamily("Segoe UI");
        Content = BuildLayout();
        Loaded += async (_, _) => await LoadAsync();
    }

    private UIElement BuildLayout()
    {
        var root = new DockPanel { Margin = new Thickness(22) };
        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        header.Children.Add(new TextBlock { Text = _module, FontSize = 24, FontWeight = FontWeights.Bold, Foreground = Brush("#172B3A") });
        header.Children.Add(new TextBlock { Text = "Terhubung langsung ke API NcPulsa. Perubahan divalidasi kembali oleh server.", Foreground = Brush("#718096"), Margin = new Thickness(0, 4, 0, 0) });
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var toolbar = new DockPanel { Margin = new Thickness(0, 0, 0, 12), LastChildFill = false };
        _search.Width = 260;
        _search.Height = 36;
        _search.Padding = new Thickness(9, 5, 9, 5);
        _search.Margin = new Thickness(0, 0, 8, 0);
        _search.ToolTip = "Cari username, nama, SKU, atau provider";
        toolbar.Children.Add(_search);
        var refresh = MakeButton("Muat ulang", async () => await LoadAsync());
        toolbar.Children.Add(refresh);
        DockPanel.SetDock(toolbar, Dock.Top);
        root.Children.Add(toolbar);

        _actions.Orientation = Orientation.Horizontal;
        _actions.Margin = new Thickness(0, 0, 0, 10);
        DockPanel.SetDock(_actions, Dock.Top);
        root.Children.Add(_actions);
        ConfigureActions();

        _grid.AutoGenerateColumns = false;
        _grid.IsReadOnly = true;
        _grid.SelectionMode = DataGridSelectionMode.Single;
        _grid.SelectionUnit = DataGridSelectionUnit.FullRow;
        _grid.HeadersVisibility = DataGridHeadersVisibility.Column;
        _grid.GridLinesVisibility = DataGridGridLinesVisibility.Horizontal;
        _grid.Background = Brushes.White;
        _grid.BorderBrush = Brush("#E3EAF0");
        _grid.CanUserAddRows = false;
        _grid.Margin = new Thickness(0, 0, 0, 8);
        DockPanel.SetDock(_grid, Dock.Top);
        root.Children.Add(_grid);

        _status.Text = "Menunggu data server…";
        _status.Foreground = Brush("#718096");
        _status.Margin = new Thickness(2, 6, 0, 0);
        DockPanel.SetDock(_status, Dock.Bottom);
        root.Children.Add(_status);
        _search.TextChanged += async (_, _) =>
        {
            if (!_loading && _module is "Kelola Member" or "Saldo" or "Produk")
                await LoadAsync();
        };
        return root;
    }

    private void ConfigureActions()
    {
        _actions.Children.Clear();
        if (_module == "Kelola Member")
            _actions.Children.Add(MakeButton("Ubah data member", EditMemberAsync));
        else if (_module == "Saldo")
            _actions.Children.Add(MakeButton("Tambah / kurangi saldo", AdjustWalletAsync));
        else if (_module == "Produk")
        {
            _actions.Children.Add(MakeButton("Tambah produk", CreateProductAsync));
            _actions.Children.Add(MakeButton("Ubah produk / harga", EditProductAsync));
        }
        else if (_module == "Harga")
            _actions.Children.Add(MakeButton("Tambah / ganti aturan harga", SavePricingRuleAsync));
        else if (_module == "Konfirmasi Deposit")
        {
            _actions.Children.Add(MakeButton("Lihat bukti transfer", OpenDepositProofAsync));
            _actions.Children.Add(MakeButton("Konfirmasi deposit", ApproveDepositAsync));
            _actions.Children.Add(MakeButton("Tolak deposit", RejectDepositAsync));
        }
        else if (_module == "Provider")
            _actions.Children.Add(new TextBlock
            {
                Text = "Halaman ini hanya membaca status. Kredensial, secret, dan sakelar produksi tidak diubah dari aplikasi desktop.",
                TextWrapping = TextWrapping.Wrap,
                Foreground = Brush("#8A5B16"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 7, 0, 0)
            });
    }

    private async Task LoadAsync()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            _status.Text = "Mengambil data dari server…";
            var search = Uri.EscapeDataString(_search.Text.Trim());
            switch (_module)
            {
                case "Kelola Member":
                    using (var json = await _api.GetAdminJsonAsync($"api/users?limit=100&offset=0"))
                        ShowRows(json.RootElement, new[] { "id", "username", "name", "email", "phone", "level", "status", "balance" });
                    break;
                case "Saldo":
                    using (var json = await _api.GetAdminJsonAsync($"api/wallets?limit=100&offset=0&search={search}"))
                        ShowRows(json.RootElement, new[] { "id", "username", "name", "phone", "level", "status", "balance" });
                    break;
                case "Produk":
                    using (var json = await _api.GetAdminJsonAsync($"api/products?limit=100&offset=0"))
                        ShowRows(json.RootElement, new[] { "id", "provider_sku", "name", "brand", "cost_price", "selling_price", "pricing_mode", "status", "product_type", "provider_active" });
                    break;
                case "Harga":
                    using (var json = await _api.GetAdminJsonAsync("api/pricing/rules"))
                        ShowRows(json.RootElement, new[] { "id", "scope", "scope_id", "level", "markup_type", "markup_value", "updated_at" });
                    break;
                case "Provider":
                    await LoadProviderStatusAsync();
                    break;
                case "Konfirmasi Deposit":
                    using (var json = await _api.GetAdminJsonAsync("api/deposits?status=pending&limit=100&offset=0"))
                    {
                        ShowRows(json.RootElement, new[] { "id", "username", "user_name", "phone", "amount", "base_amount", "unique_code", "method", "reference_code", "has_proof", "created_at", "expires_at" });
                        if (json.RootElement.TryGetProperty("summary", out var summary))
                            _status.Text = $"Menunggu: {Text(summary, "pending", "0")} | Disetujui: {Text(summary, "approved", "0")} | Ditolak: {Text(summary, "rejected", "0")}. Daftar menampilkan maksimal 100 deposit pending.";
                    }
                    break;
            }
            _status.Text = "Data berhasil dimuat. Data yang ditampilkan mengikuti izin akun server.";
        }
        catch (Exception ex)
        {
            _grid.ItemsSource = null;
            _status.Text = "Gagal memuat data: " + ex.Message;
        }
        finally { _loading = false; }
    }

    private void ShowRows(JsonElement root, string[] fields)
    {
        var table = new DataTable();
        foreach (var field in fields) table.Columns.Add(field, typeof(string));
        if (root.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in items.EnumerateArray())
            {
                var row = table.NewRow();
                foreach (var field in fields)
                    row[field] = item.TryGetProperty(field, out var value) && value.ValueKind != JsonValueKind.Null ? value.ToString() : "";
                table.Rows.Add(row);
            }
        }
        _grid.Columns.Clear();
        foreach (var field in fields)
            _grid.Columns.Add(new DataGridTextColumn { Header = Header(field), Binding = new System.Windows.Data.Binding("[" + field + "]"), MinWidth = field == "id" ? 150 : 100, Width = DataGridLength.SizeToCells });
        _grid.ItemsSource = table.DefaultView;
        _status.Text = $"Menampilkan {table.Rows.Count} baris dari server (maksimal 100 per pemuatan).";
    }

    private async Task LoadProviderStatusAsync()
    {
        var table = new DataTable();
        table.Columns.Add("Komponen");
        table.Columns.Add("Status");
        table.Columns.Add("Keterangan");
        var endpoints = new[]
        {
            ("Digiflazz API", "api/provider/digiflazz/status"),
            ("Mode produksi", "api/provider/digiflazz/control"),
            ("Kredensial Buyer", "api/provider/digiflazz/credentials"),
            ("Katalog Digiflazz", "api/provider/catalog/credentials")
        };
        foreach (var (name, path) in endpoints)
        {
            try
            {
                using var json = await _api.GetAdminJsonAsync(path);
                var root = json.RootElement;
                var state = name switch
                {
                    "Digiflazz API" => Text(root, "state", "—"),
                    "Mode produksi" => Bool(root, "productionEnabled") ? "AKTIF" : "NONAKTIF",
                    "Kredensial Buyer" => Bool(root, "productionConfigured") ? "TERKONFIGURASI" : "BELUM LENGKAP",
                    _ => Bool(root, "configured") ? "TERKONFIGURASI" : "BELUM LENGKAP"
                };
                var detail = name switch
                {
                    "Digiflazz API" => Text(root, "message", "Status berhasil dibaca."),
                    "Mode produksi" => "Sakelar produksi hanya dibaca; tidak diubah.",
                    "Kredensial Buyer" => "Username: " + Text(root, "username", "—") + ". Secret tidak pernah ditampilkan.",
                    _ => "Username: " + Text(root, "username", "—") + ". API key tidak pernah ditampilkan."
                };
                table.Rows.Add(name, state, detail);
            }
            catch (Exception ex) { table.Rows.Add(name, "TIDAK TERSEDIA", ex.Message); }
        }
        _grid.Columns.Clear();
        foreach (var field in new[] { "Komponen", "Status", "Keterangan" })
            _grid.Columns.Add(new DataGridTextColumn { Header = field, Binding = new System.Windows.Data.Binding("[" + field + "]"), Width = field == "Keterangan" ? new DataGridLength(1, DataGridLengthUnitType.Star) : DataGridLength.SizeToCells });
        _grid.ItemsSource = table.DefaultView;
    }

    private async Task OpenDepositProofAsync()
    {
        if (!TrySelected(out var row)) return;
        if (Get(row, "has_proof") is not ("1" or "True" or "true"))
        {
            MessageBox.Show(this, "Member belum mengunggah bukti transfer.", "Bukti Deposit", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            var proof = await _api.GetDepositProofAsync(Get(row, "id"));
            var extension = proof.ContentType switch
            {
                "image/jpeg" => ".jpg",
                "image/png" => ".png",
                "application/pdf" => ".pdf",
                _ => throw new InvalidOperationException("Format bukti tidak didukung.")
            };
            var directory = Path.Combine(Path.GetTempPath(), "NcPulsa", "DepositProofs");
            Directory.CreateDirectory(directory);
            var file = Path.Combine(directory, "deposit-" + Guid.NewGuid().ToString("N") + extension);
            await File.WriteAllBytesAsync(file, proof.Content);
            Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Bukti deposit tidak dapat dibuka: " + ex.Message, "Bukti Deposit", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async Task ApproveDepositAsync()
    {
        if (!TrySelected(out var row)) return;
        var depositId = Get(row, "id");
        var amount = Get(row, "amount");
        var member = Get(row, "username");
        if (MessageBox.Show(this, $"Pastikan transfer sebesar Rp {amount} dari {member} sudah benar-benar diterima.\n\nSetujui deposit ini dan tambahkan saldo member?", "Konfirmasi Deposit", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        var note = Prompt("Catatan konfirmasi (opsional)", new[] { ("note", "Catatan admin", "Pembayaran telah diverifikasi") });
        if (note is null) return;
        await RunActionAsync(async () => await _api.SendAdminJsonAsync(HttpMethod.Post,
            "api/deposits/" + Uri.EscapeDataString(depositId) + "/decision",
            new { decision = "approved", note = note["note"] }));
    }

    private async Task RejectDepositAsync()
    {
        if (!TrySelected(out var row)) return;
        var depositId = Get(row, "id");
        var note = Prompt("Tolak deposit", new[] { ("note", "Alasan penolakan (wajib)", "") });
        if (note is null) return;
        if (note["note"].Length < 5 || note["note"].Length > 180)
        {
            MessageBox.Show(this, "Alasan penolakan harus 5–180 karakter.", "Deposit", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (MessageBox.Show(this, "Tolak permintaan deposit ini? Saldo member tidak akan bertambah.", "Tolak Deposit", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        await RunActionAsync(async () => await _api.SendAdminJsonAsync(HttpMethod.Post,
            "api/deposits/" + Uri.EscapeDataString(depositId) + "/decision",
            new { decision = "rejected", note = note["note"] }));
    }

    private async Task EditMemberAsync()
    {
        if (!TrySelected(out var row)) return;
        var values = Prompt("Ubah data member", new[]
        {
            ("name", "Nama", Get(row, "name")),
            ("email", "Email", Get(row, "email")),
            ("phone", "Nomor HP", Get(row, "phone")),
            ("level", "Level (user/reseller/agen)", Get(row, "level")),
            ("status", "Status (active/inactive/blocked)", Get(row, "status"))
        });
        if (values is null) return;
        await RunActionAsync(async () => await _api.SendAdminJsonAsync(HttpMethod.Patch,
            "api/users/" + Uri.EscapeDataString(Get(row, "id")),
            new { name = values["name"], email = values["email"], phone = values["phone"], level = values["level"], status = values["status"] }));
    }

    private async Task AdjustWalletAsync()
    {
        if (!TrySelected(out var row)) return;
        var values = Prompt("Penyesuaian saldo member", new[]
        {
            ("direction", "Arah (credit/debit)", "credit"),
            ("amount", "Nominal rupiah", ""),
            ("reason", "Alasan (5–180 karakter)", "")
        });
        if (values is null) return;
        if (!long.TryParse(values["amount"], NumberStyles.None, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
        {
            MessageBox.Show(this, "Nominal harus bilangan bulat positif.", "Saldo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        await RunActionAsync(async () => await _api.SendAdminJsonAsync(HttpMethod.Post, "api/wallet/adjust",
            new { user_id = Get(row, "id"), amount, direction = values["direction"], reason = values["reason"] }));
    }

    private async Task CreateProductAsync()
    {
        var values = Prompt("Tambah produk", new[]
        {
            ("provider_sku", "SKU Provider (boleh kosong)", ""),
            ("name", "Nama produk", ""),
            ("category_id", "ID kategori (wajib)", ""),
            ("brand", "Brand", ""),
            ("cost_price", "Harga modal", "0"),
            ("selling_price", "Harga jual", "1000"),
            ("product_type", "Jenis (prepaid/postpaid)", "prepaid"),
            ("pricing_mode", "Mode harga (automatic/manual)", "automatic"),
            ("status", "Status (active/inactive)", "active")
        });
        if (values is null) return;
        if (!long.TryParse(values["cost_price"], NumberStyles.None, CultureInfo.InvariantCulture, out var cost) ||
            !long.TryParse(values["selling_price"], NumberStyles.None, CultureInfo.InvariantCulture, out var selling))
        {
            MessageBox.Show(this, "Harga modal dan jual harus bilangan bulat.", "Produk", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        await RunActionAsync(async () => await _api.SendAdminJsonAsync(HttpMethod.Post, "api/products",
            new { provider_sku = values["provider_sku"], name = values["name"], category_id = values["category_id"], brand = values["brand"], cost_price = cost, selling_price = selling, product_type = values["product_type"], pricing_mode = values["pricing_mode"], status = values["status"] }));
    }

    private async Task EditProductAsync()
    {
        if (!TrySelected(out var row)) return;
        var values = Prompt("Ubah produk dan harga", new[]
        {
            ("name", "Nama produk", Get(row, "name")),
            ("brand", "Brand", Get(row, "brand")),
            ("cost_price", "Harga modal", Get(row, "cost_price")),
            ("selling_price", "Harga jual", Get(row, "selling_price")),
            ("status", "Status (active/inactive)", Get(row, "status")),
            ("pricing_mode", "Mode harga (automatic/manual)", Get(row, "pricing_mode"))
        });
        if (values is null) return;
        if (!long.TryParse(values["cost_price"], NumberStyles.None, CultureInfo.InvariantCulture, out var cost) ||
            !long.TryParse(values["selling_price"], NumberStyles.None, CultureInfo.InvariantCulture, out var selling))
        {
            MessageBox.Show(this, "Harga modal dan jual harus bilangan bulat.", "Produk", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        await RunActionAsync(async () => await _api.SendAdminJsonAsync(HttpMethod.Patch,
            "api/products/" + Uri.EscapeDataString(Get(row, "id")),
            new { name = values["name"], brand = values["brand"], cost_price = cost, selling_price = selling, status = values["status"], pricing_mode = values["pricing_mode"] }));
    }

    private async Task SavePricingRuleAsync()
    {
        var values = Prompt("Aturan harga", new[]
        {
            ("scope", "Cakupan (default/level/product/category/brand)", "default"),
            ("scope_id", "ID produk/kategori atau brand", ""),
            ("level", "Level member (user/reseller/agen)", ""),
            ("markup_type", "Jenis (fixed/percent/manual)", "fixed"),
            ("markup_value", "Nilai rupiah / persen", "1000")
        });
        if (values is null) return;
        if (!long.TryParse(values["markup_value"], NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value < 0)
        {
            MessageBox.Show(this, "Nilai aturan harus bilangan bulat non-negatif.", "Harga", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        await RunActionAsync(async () => await _api.SendAdminJsonAsync(HttpMethod.Post, "api/pricing/rules",
            new { scope = values["scope"], scope_id = values["scope_id"], level = values["level"], markup_type = values["markup_type"], markup_value = value }));
    }

    private async Task RunActionAsync(Func<Task<JsonDocument>> action)
    {
        try
        {
            using var result = await action();
            MessageBox.Show(this, "Perubahan diterima server NcPulsa.", "Berhasil", MessageBoxButton.OK, MessageBoxImage.Information);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Perubahan ditolak", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private bool TrySelected(out DataRowView row)
    {
        row = _grid.SelectedItem as DataRowView ?? null!;
        if (row is not null) return true;
        MessageBox.Show(this, "Pilih satu baris terlebih dahulu.", "NcPulsa Admin", MessageBoxButton.OK, MessageBoxImage.Information);
        return false;
    }

    private static Dictionary<string, string>? Prompt(string title, (string Key, string Label, string Value)[] fields)
    {
        var dialog = new Window { Title = title, Width = 480, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize, Background = Brushes.White };
        var panel = new StackPanel();
        var inputs = new Dictionary<string, TextBox>();
        foreach (var field in fields)
        {
            panel.Children.Add(new TextBlock { Text = field.Label, Foreground = Brush("#536575"), Margin = new Thickness(0, 8, 0, 4) });
            var box = new TextBox { Text = field.Value, Height = 34, Padding = new Thickness(8, 5, 8, 5) };
            inputs[field.Key] = box;
            panel.Children.Add(box);
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        var cancel = new Button { Content = "Batal", Width = 90, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(8) };
        cancel.Click += (_, _) => dialog.DialogResult = false;
        var save = new Button { Content = "Simpan", Width = 90, Padding = new Thickness(8), Background = Brush("#17A2B8"), Foreground = Brushes.White };
        save.Click += (_, _) => dialog.DialogResult = true;
        buttons.Children.Add(cancel); buttons.Children.Add(save); panel.Children.Add(buttons);
        dialog.Content = panel;
        if (dialog.ShowDialog() != true) return null;
        return inputs.ToDictionary(x => x.Key, x => x.Value.Text.Trim());
    }

    private static Button MakeButton(string text, Func<Task> action)
    {
        var button = new Button { Content = text, Padding = new Thickness(14, 8, 14, 8), Margin = new Thickness(0, 0, 8, 0), Background = Brush("#17A2B8"), Foreground = Brushes.White, BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand };
        button.Click += async (_, _) => await action();
        return button;
    }

    private static string Header(string key) => key switch
    {
        "id" => "ID", "provider_sku" => "SKU Provider", "cost_price" => "Harga Modal",
        "selling_price" => "Harga Jual", "markup_value" => "Nilai Aturan",
        "markup_type" => "Jenis Aturan", "scope_id" => "Target ID",
        "provider_active" => "Provider Aktif", "product_type" => "Jenis Produk",
        "updated_at" => "Diperbarui", "user_name" => "Nama Member", "amount" => "Nominal Deposit",
        "base_amount" => "Nominal Dasar", "unique_code" => "Kode Unik", "reference_code" => "Kode Referensi",
        "has_proof" => "Bukti Diupload", "expires_at" => "Kedaluwarsa", _ => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(key.Replace('_', ' '))
    };
    private static string Get(DataRowView row, string key) => row.DataView.Table.Columns.Contains(key) ? Convert.ToString(row[key], CultureInfo.InvariantCulture) ?? "" : "";
    private static string Text(JsonElement root, string name, string fallback) => root.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value.ToString() : fallback;
    private static bool Bool(JsonElement root, string name) => root.TryGetProperty(name, out var value) && (value.ValueKind == JsonValueKind.True || value.ToString() == "1");
    private static SolidColorBrush Brush(string color) => new((Color)ColorConverter.ConvertFromString(color));
}
