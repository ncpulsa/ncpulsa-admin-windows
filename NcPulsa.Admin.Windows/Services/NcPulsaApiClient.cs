using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace NcPulsa.Admin.Windows.Services;

public sealed record AdminSession(
    string Id,
    string Username,
    string DisplayName,
    string Role,
    IReadOnlyList<string> Permissions);

/// <summary>
/// Native WPF client for the existing NcPulsa admin API.
/// The HttpOnly session cookie stays in memory and is never written to disk.
/// </summary>
public sealed class NcPulsaApiClient : IDisposable
{
    // Public service endpoint and the already-allowed web-panel origin.
    // The Origin header is required by the current Worker write-request guard.
    private const string ApiBaseUrl = "https://ncpulsa-api.ncpulsa.workers.dev/";
    private const string AllowedOrigin = "https://ncpulsa-admin-panel.pages.dev";

    private readonly HttpClient _http;

    public NcPulsaApiClient()
    {
        var cookies = new CookieContainer();
        var handler = new HttpClientHandler
        {
            CookieContainer = cookies,
            UseCookies = true,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };
        _http = new HttpClient(handler)
        {
            BaseAddress = new Uri(ApiBaseUrl),
            Timeout = TimeSpan.FromSeconds(25)
        };
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }

    public async Task<AdminSession> LoginAsync(string username, string password, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Post, "api/auth/login",
            JsonSerializer.Serialize(new { username, password }), cancellationToken);
        using var loginJson = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, loginJson);

        using var meResponse = await SendAsync(HttpMethod.Get, "api/auth/me", null, cancellationToken);
        using var meJson = await ReadJsonAsync(meResponse, cancellationToken);
        EnsureSuccess(meResponse, meJson);

        var admin = meJson.RootElement.GetProperty("admin");
        var permissions = admin.TryGetProperty("permissions", out var permissionArray)
            && permissionArray.ValueKind == JsonValueKind.Array
                ? permissionArray.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToArray()
                : Array.Empty<string>();

        return new AdminSession(
            GetString(admin, "id"),
            GetString(admin, "username"),
            GetString(admin, "display_name"),
            GetString(admin, "role"),
            permissions);
    }

    public async Task<JsonDocument> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Get, "api/dashboard", null, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<List<TransactionHistoryRow>> GetTransactionsAsync(string? status = null, CancellationToken cancellationToken = default)
    {
        var path = "api/transactions?limit=100&offset=0";
        if (!string.IsNullOrWhiteSpace(status)) path += "&status=" + Uri.EscapeDataString(status);
        using var response = await SendAsync(HttpMethod.Get, path, null, cancellationToken);
        using var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        if (!json.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            return new List<TransactionHistoryRow>();
        return items.EnumerateArray().Select(item => new TransactionHistoryRow(
            ReadText(item, "created_at"), ReadText(item, "username"), ReadText(item, "product_name"),
            ReadText(item, "destination"), ReadLong(item, "selling_price"), ReadText(item, "status"),
            string.IsNullOrWhiteSpace(ReadText(item, "serial_number")) ? ReadText(item, "provider_ref") : ReadText(item, "serial_number")
        )).ToList();
    }

    private static string ReadText(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value.ToString() : "";

    private static long ReadLong(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt64(out var number) ? number : 0;

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Post, "api/auth/logout", "{}", cancellationToken);
        using var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, string? json, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.TryAddWithoutValidation("Origin", AllowedOrigin);
        if (json is not null)
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        return await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        try { return JsonDocument.Parse(body); }
        catch (JsonException) { throw new InvalidOperationException("Server NcPulsa mengirim respons yang tidak dapat dibaca."); }
    }

    private static void EnsureSuccess(HttpResponseMessage response, JsonDocument json)
    {
        if (response.IsSuccessStatusCode) return;
        var message = json.RootElement.TryGetProperty("error", out var error)
            ? error.GetString()
            : null;
        throw new InvalidOperationException(string.IsNullOrWhiteSpace(message)
            ? $"Permintaan ke server gagal (HTTP {(int)response.StatusCode})."
            : message);
    }

    private static string GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.GetString() ?? "" : "";

    public void Dispose() => _http.Dispose();
}

public sealed record TransactionHistoryRow(string CreatedAt, string Username, string ProductName, string Destination, long SellingPrice, string Status, string SerialOrReference)
{
    public string SellingPriceDisplay => "Rp " + SellingPrice.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("id-ID"));
}
