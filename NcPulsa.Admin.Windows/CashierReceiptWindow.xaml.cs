using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using NcPulsa.Admin.Windows.Services;

namespace NcPulsa.Admin.Windows;

public partial class CashierReceiptWindow : Window
{
    private readonly CashierHistoryRow _sale;
    private readonly FlowDocument _document;

    public CashierReceiptWindow(CashierHistoryRow sale)
    {
        _sale = sale ?? throw new ArgumentNullException(nameof(sale));
        if (!string.Equals(_sale.Status, "success", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Struk penjualan hanya dapat dicetak setelah transaksi berstatus sukses.");
        InitializeComponent();
        _document = BuildReceipt(sale);
        ReceiptDocumentViewer.Document = _document;
    }

    private static FlowDocument BuildReceipt(CashierHistoryRow sale)
    {
        var culture = CultureInfo.GetCultureInfo("id-ID");
        var document = new FlowDocument
        {
            PageWidth = 280,
            PagePadding = new Thickness(12),
            ColumnWidth = 280,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 10,
            TextAlignment = TextAlignment.Left
        };

        void AddLine(string value, bool bold = false, double size = 10, TextAlignment alignment = TextAlignment.Left)
        {
            var paragraph = new Paragraph
            {
                Margin = new Thickness(0, 1, 0, 1),
                TextAlignment = alignment,
                FontSize = size,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal
            };
            paragraph.Inlines.Add(new Run(value));
            document.Blocks.Add(paragraph);
        }

        void AddSeparator() => AddLine("--------------------------------");

        AddLine("NcPulsa", true, 18, TextAlignment.Center);
        AddLine("BUKTI TRANSAKSI LOKET", true, 9, TextAlignment.Center);
        AddSeparator();
        AddLine("ID: " + Safe(sale.Id));
        AddLine("Tanggal: " + Safe(sale.CreatedAt));
        AddLine("Status: " + Safe(sale.Status).ToUpperInvariant(), true);
        AddSeparator();
        AddLine("Produk");
        AddLine(Safe(sale.ProductName), true);
        AddLine("Tujuan : " + Safe(sale.Destination));
        AddSeparator();
        AddLine("Metode : " + PaymentLabel(sale.PaymentMethod));
        AddLine("TOTAL  : Rp " + sale.SellingPrice.ToString("N0", culture), true, 12);
        if (!string.IsNullOrWhiteSpace(sale.ProviderSerial))
            AddLine("SN     : " + Safe(sale.ProviderSerial));
        else if (!string.IsNullOrWhiteSpace(sale.ProviderReference))
            AddLine("Ref    : " + Safe(sale.ProviderReference));
        if (!string.IsNullOrWhiteSpace(sale.ProviderMessage))
            AddLine("Info   : " + Safe(sale.ProviderMessage));
        AddSeparator();
        AddLine("Simpan struk ini sebagai bukti transaksi.", false, 9, TextAlignment.Center);
        AddLine("Terima kasih telah menggunakan NcPulsa.", false, 9, TextAlignment.Center);
        return document;
    }

    private static string PaymentLabel(string method) => method switch
    {
        "cash" => "Tunai",
        "member_wallet" => "Saldo Member",
        _ => Safe(method)
    };

    private static string Safe(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "-" : value.Trim();

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new PrintDialog();
        if (dialog.ShowDialog() != true) return;
        var printable = new FlowDocument
        {
            PageWidth = 280,
            PagePadding = new Thickness(8),
            ColumnWidth = 280,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 10
        };
        foreach (var block in _document.Blocks)
        {
            if (block is Paragraph paragraph)
            {
                var copy = new Paragraph
                {
                    Margin = paragraph.Margin,
                    FontSize = paragraph.FontSize,
                    FontWeight = paragraph.FontWeight,
                    TextAlignment = paragraph.TextAlignment
                };
                foreach (var inline in paragraph.Inlines)
                    if (inline is Run run) copy.Inlines.Add(new Run(run.Text));
                printable.Blocks.Add(copy);
            }
        }
        printable.PageWidth = dialog.PrintableAreaWidth;
        printable.PageHeight = dialog.PrintableAreaHeight;
        printable.PagePadding = new Thickness(12);
        printable.ColumnWidth = printable.PageWidth - printable.PagePadding.Left - printable.PagePadding.Right;
        IDocumentPaginatorSource paginator = printable;
        dialog.PrintDocument(paginator.DocumentPaginator, "Struk NcPulsa - " + Safe(_sale.Id));
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}