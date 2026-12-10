using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;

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
    // Public service endpoint and a temporary compatibility Origin for the
    // existing Worker request guard. A desktop client can forge this header:
    // it is NOT device authentication and must never authorize privileged actions.
    // Cashier writes stay disabled until the server has a dedicated desktop auth flow.
    private const string ApiBaseUrl = "https://ncpulsa-api.ncpulsa.workers.dev/";
    private const string CompatibilityOrigin = "https://ncpulsa-admin-panel.pages.dev";

    private readonly HttpClient _http;
    private readonly CookieContainer _cookies = new();

    public NcPulsaApiClient()
    {
        RestoreSavedCookies();
        var cookies = _cookies;
        var handler = new HttpClientHandler
        {
            CookieContainer = cookies,
            UseCookies = true,
            AllowAutoRedirect = false,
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

        if (!meJson.RootElement.TryGetProperty("admin", out var admin) || admin.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("Server tidak mengembalikan identitas akun admin yang valid.");

        var id = GetString(admin, "id").Trim();
        var accountName = GetString(admin, "username").Trim();
        var displayName = GetString(admin, "display_name").Trim();
        var role = GetString(admin, "role").Trim();
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(accountName) || string.IsNullOrWhiteSpace(role))
            throw new InvalidOperationException("Identitas akun dari server tidak lengkap. Login ditolak demi keamanan.");

        var permissions = admin.TryGetProperty("permissions", out var permissionArray)
            && permissionArray.ValueKind == JsonValueKind.Array
                ? permissionArray.EnumerateArray()
                    .Where(x => x.ValueKind == JsonValueKind.String)
                    .Select(x => x.GetString()?.Trim() ?? "")
                    .Where(x => x.Length > 0)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray()
                : Array.Empty<string>();

        var session = new AdminSession(id, accountName, displayName, role, permissions);
        SaveCookies();
        return session;
    }

    /// <summary>Revalidates the locally protected server cookie before reusing a saved login.</summary>
    public async Task<AdminSession?> TryRestoreSessionAsync(CancellationToken cancellationToken = default)
    {
        if (_cookies.GetCookies(new Uri(ApiBaseUrl)).Count == 0)
            return null;

        try
        {
            using var response = await SendAsync(HttpMethod.Get, "api/auth/me", null, cancellationToken);
            using var json = await ReadJsonAsync(response, cancellationToken);
            EnsureSuccess(response, json);
            if (!json.RootElement.TryGetProperty("admin", out var admin) || admin.ValueKind != JsonValueKind.Object)
                throw new InvalidOperationException("Sesi tersimpan tidak memiliki identitas admin yang valid.");

            var id = GetString(admin, "id").Trim();
            var username = GetString(admin, "username").Trim();
            var displayName = GetString(admin, "display_name").Trim();
            var role = GetString(admin, "role").Trim();
            if (id.Length == 0 || username.Length == 0 || role.Length == 0)
                throw new InvalidOperationException("Identitas sesi tersimpan tidak lengkap.");

            var permissions = admin.TryGetProperty("permissions", out var permissionArray)
                && permissionArray.ValueKind == JsonValueKind.Array
                    ? permissionArray.EnumerateArray()
                        .Where(x => x.ValueKind == JsonValueKind.String)
                        .Select(x => x.GetString()?.Trim() ?? "")
                        .Where(x => x.Length > 0)
                        .Distinct(StringComparer.Ordinal)
                        .ToArray()
                    : Array.Empty<string>();
            return new AdminSession(id, username, displayName, role, permissions);
        }
        catch
        {
            ClearSavedSession();
            throw;
        }
    }

    public void ClearSavedSession()
    {
        try { SessionCookieStore.Delete(); } catch { }
        foreach (Cookie cookie in _cookies.GetCookies(new Uri(ApiBaseUrl)))
        {
            cookie.Expired = true;
            cookie.Expires = DateTime.UtcNow.AddDays(-1);
        }
    }

    private void RestoreSavedCookies()
    {
        try
        {
            foreach (var cookie in SessionCookieStore.Load())
                _cookies.Add(new Uri(ApiBaseUrl), cookie);
        }
        catch
        {
            SessionCookieStore.Delete();
        }
    }

    private void SaveCookies()
    {
        var cookies = _cookies.GetCookies(new Uri(ApiBaseUrl)).Cast<Cookie>().ToArray();
        SessionCookieStore.Save(cookies);
    }

    public async Task<JsonDocument> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Get, "api/dashboard", null, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<PagedResult<TransactionHistoryRow>> GetTransactionsPageAsync(
        string? status = null, int offset = 0, int limit = 50, CancellationToken cancellationToken = default)
    {
        var safeOffset = Math.Max(0, offset);
        var safeLimit = Math.Clamp(limit, 1, 100);
        var path = $"api/transactions?limit={safeLimit}&offset={safeOffset}";
        if (!string.IsNullOrWhiteSpace(status)) path += "&status=" + Uri.EscapeDataString(status);
        using var response = await SendAsync(HttpMethod.Get, path, null, cancellationToken);
        using var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        var root = json.RootElement;
        var rows = root.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array
            ? items.EnumerateArray().Select(item => new TransactionHistoryRow(
                ReadText(item, "created_at"), ReadText(item, "username"), ReadText(item, "product_name"),
                ReadText(item, "destination"), ReadLong(item, "selling_price"), ReadText(item, "status"),
                string.IsNullOrWhiteSpace(ReadText(item, "serial_number")) ? ReadText(item, "provider_ref") : ReadText(item, "serial_number")
            )).ToList()
            : new List<TransactionHistoryRow>();
        return new PagedResult<TransactionHistoryRow>(rows, ReadInt(root, "total", rows.Count),
            ReadInt(root, "limit", safeLimit), ReadInt(root, "offset", safeOffset));
    }

    public async Task<List<TransactionHistoryRow>> GetTransactionsAsync(
        string? status = null, CancellationToken cancellationToken = default)
        => (await GetTransactionsPageAsync(status, cancellationToken: cancellationToken)).Items.ToList();


    // Cashier endpoints are implemented on the backend feature branch. These
    // methods are deliberately not wired to the live UI until that backend
    // branch is reviewed, migrated and deployed with explicit approval.
    public async Task<JsonDocument> GetCashierMeAsync(CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Get, "api/cashier/me", null, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<PagedResult<CashierProduct>> GetCashierCatalogPageAsync(
        string? search = null, string? category = null, int offset = 0, int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var safeOffset = Math.Max(0, offset);
        var safeLimit = Math.Clamp(limit, 1, 100);
        var query = $"api/cashier/catalog?limit={safeLimit}&offset={safeOffset}";
        if (!string.IsNullOrWhiteSpace(search)) query += "&search=" + Uri.EscapeDataString(search.Trim());
        if (!string.IsNullOrWhiteSpace(category)) query += "&category=" + Uri.EscapeDataString(category.Trim());
        using var response = await SendAsync(HttpMethod.Get, query, null, cancellationToken);
        using var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        var root = json.RootElement;
        var items = root.TryGetProperty("items", out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().Select(item => new CashierProduct(
                ReadText(item, "id"), ReadText(item, "name"), ReadText(item, "brand"),
                ReadText(item, "product_type"), ReadLong(item, "selling_price"),
                ReadText(item, "category_name"), ReadText(item, "category_slug")
            )).ToList()
            : new List<CashierProduct>();
        var categories = root.TryGetProperty("categories", out var categoryArray) && categoryArray.ValueKind == JsonValueKind.Array
            ? categoryArray.EnumerateArray().Select(item => new CashierCategory(ReadText(item, "slug"), ReadText(item, "name"))).ToList()
            : new List<CashierCategory>();
        return new PagedResult<CashierProduct>(items, ReadInt(root, "total", items.Count),
            ReadInt(root, "limit", safeLimit), ReadInt(root, "offset", safeOffset), categories);
    }

    public async Task<List<CashierProduct>> GetCashierCatalogAsync(
        string? search = null, string? category = null, int offset = 0, int limit = 100,
        CancellationToken cancellationToken = default)
        => (await GetCashierCatalogPageAsync(search, category, offset, limit, cancellationToken)).Items.ToList();

    // Separate postpaid lifecycle: inquiry snapshot, explicit payment, and status recheck.
    // These endpoints exist only on the backend development branch until reviewed/deployed.
    public async Task<JsonDocument> CreateCashierPostpaidInquiryAsync(
        string productId, string destination, string paymentMethod, string? memberId = null,
        CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Serialize(new {
            product_id = productId, destination, payment_method = paymentMethod, member_id = memberId
        });
        using var response = await SendAsync(HttpMethod.Post, "api/cashier/postpaid/inquiries", payload, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<JsonDocument> PayCashierPostpaidAsync(
        string inquiryId, string paymentMethod, string idempotencyKey,
        long? cashReceived = null, string? authorizationId = null,
        CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Serialize(new {
            payment_method = paymentMethod, idempotency_key = idempotencyKey,
            cash_received = cashReceived, authorization_id = authorizationId
        });
        using var response = await SendAsync(HttpMethod.Post,
            "api/cashier/postpaid/inquiries/" + Uri.EscapeDataString(inquiryId) + "/pay",
            payload, cancellationToken, new Dictionary<string, string> { ["Idempotency-Key"] = idempotencyKey });
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<JsonDocument> RecheckCashierPostpaidSaleAsync(
        string saleId, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Post,
            "api/cashier/postpaid/sales/" + Uri.EscapeDataString(saleId) + "/recheck", "{}", cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<JsonDocument> CreateCashierQuoteAsync(
        string productId, string destination, string paymentMethod, string? memberId = null,
        CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Serialize(new {
            product_id = productId, destination, payment_method = paymentMethod, member_id = memberId
        });
        using var response = await SendAsync(HttpMethod.Post, "api/cashier/quotes", payload, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }


    public async Task<JsonDocument> CreateCashierAuthorizationAsync(
        string quoteId, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Post,
            "api/cashier/quotes/" + Uri.EscapeDataString(quoteId) + "/authorization", "{}", cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<JsonDocument> GetCashierAuthorizationAsync(
        string quoteId, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Get,
            "api/cashier/quotes/" + Uri.EscapeDataString(quoteId) + "/authorization", null, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<JsonDocument> CommitCashierSaleAsync(
        string quoteId, string paymentMethod, string idempotencyKey,
        long? cashReceived = null, string? authorizationId = null,
        CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Serialize(new {
            quote_id = quoteId, payment_method = paymentMethod,
            cash_received = cashReceived, authorization_id = authorizationId,
            idempotency_key = idempotencyKey
        });
        using var response = await SendAsync(HttpMethod.Post, "api/cashier/sales/commit", payload,
            cancellationToken, new Dictionary<string, string> { ["Idempotency-Key"] = idempotencyKey });
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<PagedResult<CashierHistoryRow>> GetCashierHistoryPageAsync(
        string? status = null, int offset = 0, int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var safeOffset = Math.Max(0, offset);
        var safeLimit = Math.Clamp(limit, 1, 100);
        var path = $"api/cashier/history?limit={safeLimit}&offset={safeOffset}";
        if (!string.IsNullOrWhiteSpace(status)) path += "&status=" + Uri.EscapeDataString(status);
        using var response = await SendAsync(HttpMethod.Get, path, null, cancellationToken);
        using var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        var root = json.RootElement;
        var items = root.TryGetProperty("items", out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().Select(item => new CashierHistoryRow(
                ReadText(item, "id"), ReadText(item, "created_at"), ReadText(item, "product_name"),
                ReadText(item, "destination"), ReadLong(item, "selling_price"),
                ReadText(item, "payment_method"), ReadText(item, "status"),
                ReadText(item, "provider_serial"), ReadText(item, "provider_ref"),
                ReadText(item, "provider_message")
            )).ToList()
            : new List<CashierHistoryRow>();
        return new PagedResult<CashierHistoryRow>(items, ReadInt(root, "total", items.Count),
            ReadInt(root, "limit", safeLimit), ReadInt(root, "offset", safeOffset));
    }

    public async Task<List<CashierHistoryRow>> GetCashierHistoryAsync(
        string? status = null, int offset = 0, int limit = 100,
        CancellationToken cancellationToken = default)
        => (await GetCashierHistoryPageAsync(status, offset, limit, cancellationToken)).Items.ToList();

    public async Task<JsonDocument> GetCurrentCashierShiftAsync(CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Get, "api/cashier/shifts/current", null, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<JsonDocument> OpenCashierShiftAsync(long openingCash, CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Serialize(new { opening_cash = openingCash });
        using var response = await SendAsync(HttpMethod.Post, "api/cashier/shifts/open", payload, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<JsonDocument> CloseCashierShiftAsync(string shiftId, long closingCash, CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Serialize(new { closing_cash = closingCash });
        using var response = await SendAsync(HttpMethod.Post,
            "api/cashier/shifts/" + Uri.EscapeDataString(shiftId) + "/close", payload, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<JsonDocument> GetCashierShiftHistoryAsync(int limit = 30, int offset = 0, CancellationToken cancellationToken = default)
    {
        var safeLimit = Math.Clamp(limit, 1, 100);
        var safeOffset = Math.Max(0, offset);
        using var response = await SendAsync(HttpMethod.Get,
            $"api/cashier/shifts/history?limit={safeLimit}&offset={safeOffset}", null, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<JsonDocument> ResumeCashierSaleAsync(string saleId, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Post,
            "api/cashier/sales/" + Uri.EscapeDataString(saleId) + "/resume", "{}", cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<JsonDocument> RecheckCashierSaleAsync(string saleId, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Post,
            "api/cashier/sales/" + Uri.EscapeDataString(saleId) + "/recheck", "{}", cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }


    // Admin-only cashier management/reporting. The backend remains the
    // authority for these permissions; hiding a desktop menu is not security.
    public async Task<JsonDocument> GetCashierStaffAsync(CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Get, "api/cashiers/staff", null, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<JsonDocument> CreateCashierStaffAsync(
        string username, string displayName, string email, string password,
        CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Serialize(new {
            username, display_name = displayName, email, password
        });
        using var response = await SendAsync(HttpMethod.Post, "api/cashiers/staff", payload, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<JsonDocument> UpdateCashierStaffAsync(
        string cashierId, string? status = null, string? displayName = null,
        CancellationToken cancellationToken = default)
    {
        var changes = new Dictionary<string, object?>();
        if (status is not null) changes["status"] = status;
        if (displayName is not null) changes["display_name"] = displayName;
        if (changes.Count == 0) throw new ArgumentException("Perubahan akun kasir belum diisi.");
        var payload = JsonSerializer.Serialize(changes);
        using var response = await SendAsync(HttpMethod.Patch,
            "api/cashiers/staff/" + Uri.EscapeDataString(cashierId), payload, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<JsonDocument> GetCashierSalesAsync(
        string? from = null, string? to = null, string? status = null,
        string? cashierId = null, int offset = 0, int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var safeOffset = Math.Max(0, offset);
        var safeLimit = Math.Clamp(limit, 1, 100);
        var query = $"api/cashiers/sales?limit={safeLimit}&offset={safeOffset}";
        if (!string.IsNullOrWhiteSpace(from)) query += "&from=" + Uri.EscapeDataString(from);
        if (!string.IsNullOrWhiteSpace(to)) query += "&to=" + Uri.EscapeDataString(to);
        if (!string.IsNullOrWhiteSpace(status)) query += "&status=" + Uri.EscapeDataString(status);
        if (!string.IsNullOrWhiteSpace(cashierId)) query += "&cashier_id=" + Uri.EscapeDataString(cashierId);
        using var response = await SendAsync(HttpMethod.Get, query, null, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<PagedResult<CashierAdminSale>> GetCashierSalesPageAsync(
        string? from = null, string? to = null, string? status = null,
        string? cashierId = null, int offset = 0, int limit = 50,
        CancellationToken cancellationToken = default)
    {
        var safeOffset = Math.Max(0, offset);
        var safeLimit = Math.Clamp(limit, 1, 100);
        var query = $"api/cashiers/sales?limit={safeLimit}&offset={safeOffset}";
        if (!string.IsNullOrWhiteSpace(from)) query += "&from=" + Uri.EscapeDataString(from);
        if (!string.IsNullOrWhiteSpace(to)) query += "&to=" + Uri.EscapeDataString(to);
        if (!string.IsNullOrWhiteSpace(status)) query += "&status=" + Uri.EscapeDataString(status);
        if (!string.IsNullOrWhiteSpace(cashierId)) query += "&cashier_id=" + Uri.EscapeDataString(cashierId);
        using var response = await SendAsync(HttpMethod.Get, query, null, cancellationToken);
        using var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        var root = json.RootElement;
        var items = root.TryGetProperty("items", out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().Select(item => new CashierAdminSale(
                ReadText(item, "id"), ReadText(item, "cashier_admin_id"),
                ReadText(item, "cashier_name"), ReadText(item, "cashier_username"),
                ReadText(item, "created_at"), ReadText(item, "product_name"),
                ReadText(item, "destination"), ReadText(item, "payment_method"),
                ReadLong(item, "selling_price"), ReadLong(item, "profit"),
                ReadText(item, "status"), ReadText(item, "provider_serial"),
                ReadText(item, "provider_ref")
            )).ToList()
            : new List<CashierAdminSale>();
        return new PagedResult<CashierAdminSale>(items, ReadInt(root, "total", items.Count),
            ReadInt(root, "limit", safeLimit), ReadInt(root, "offset", safeOffset));
    }

    public async Task<JsonDocument> GetCashierReportsAsync(
        string? from = null, string? to = null, CancellationToken cancellationToken = default)
    {
        var query = "api/cashiers/reports";
        var parameters = new List<string>();
        if (!string.IsNullOrWhiteSpace(from)) parameters.Add("from=" + Uri.EscapeDataString(from));
        if (!string.IsNullOrWhiteSpace(to)) parameters.Add("to=" + Uri.EscapeDataString(to));
        if (parameters.Count > 0) query += "?" + string.Join("&", parameters);
        using var response = await SendAsync(HttpMethod.Get, query, null, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<JsonDocument> GetCashierShiftsAsync(
        string? from = null, string? to = null, string? status = null,
        int limit = 50, int offset = 0, CancellationToken cancellationToken = default)
    {
        var parameters = new List<string>
        {
            "limit=" + Math.Clamp(limit, 1, 100),
            "offset=" + Math.Max(0, offset)
        };
        if (!string.IsNullOrWhiteSpace(from)) parameters.Add("from=" + Uri.EscapeDataString(from));
        if (!string.IsNullOrWhiteSpace(to)) parameters.Add("to=" + Uri.EscapeDataString(to));
        if (!string.IsNullOrWhiteSpace(status)) parameters.Add("status=" + Uri.EscapeDataString(status));
        using var response = await SendAsync(HttpMethod.Get,
            "api/cashiers/shifts?" + string.Join("&", parameters), null, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<JsonDocument> GetCashierActivityAsync(
        int limit = 50, CancellationToken cancellationToken = default)
    {
        var safeLimit = Math.Clamp(limit, 1, 100);
        using var response = await SendAsync(HttpMethod.Get,
            "api/cashiers/activity?limit=" + safeLimit, null, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    // Admin management modules use the same authenticated cookie session.
    // The Worker remains the authority for permission checks and validation.
    public async Task<JsonDocument> GetAdminJsonAsync(string path, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path) || path.StartsWith('/') || path.Contains("..") || path.Contains("://"))
            throw new ArgumentException("Path API admin tidak valid.", nameof(path));
        using var response = await SendAsync(HttpMethod.Get, path, null, cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    public async Task<(byte[] Content, string ContentType)> GetDepositProofAsync(string depositId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(depositId))
            throw new ArgumentException("ID deposit wajib diisi.", nameof(depositId));
        var path = "api/deposits/" + Uri.EscapeDataString(depositId) + "/proof";
        using var response = await SendAsync(HttpMethod.Get, path, null, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            using var error = await ReadJsonAsync(response, cancellationToken);
            EnsureSuccess(response, error);
        }
        var contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        if (contentType is not ("image/jpeg" or "image/png" or "application/pdf"))
            throw new InvalidOperationException("Format bukti deposit tidak didukung.");
        return (await response.Content.ReadAsByteArrayAsync(cancellationToken), contentType);
    }

    public async Task<JsonDocument> SendAdminJsonAsync(HttpMethod method, string path, object payload, CancellationToken cancellationToken = default)
    {
        if (method != HttpMethod.Post && method != HttpMethod.Patch && method != HttpMethod.Put)
            throw new ArgumentException("Metode perubahan API tidak diizinkan.", nameof(method));
        if (string.IsNullOrWhiteSpace(path) || path.StartsWith('/') || path.Contains("..") || path.Contains("://"))
            throw new ArgumentException("Path API admin tidak valid.", nameof(path));
        using var response = await SendAsync(method, path, JsonSerializer.Serialize(payload), cancellationToken);
        var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        return json;
    }

    private static string ReadText(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value.ToString() : "";

    private static long ReadLong(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt64(out var number) ? number : 0;

    private static int ReadInt(JsonElement element, string name, int fallback) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : fallback;

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Post, "api/auth/logout", "{}", cancellationToken);
        using var json = await ReadJsonAsync(response, cancellationToken);
        EnsureSuccess(response, json);
        ClearSavedSession();
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, string? json, CancellationToken cancellationToken,
        IReadOnlyDictionary<string, string>? extraHeaders = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.TryAddWithoutValidation("Origin", CompatibilityOrigin);
        if (extraHeaders is not null)
            foreach (var header in extraHeaders) request.Headers.TryAddWithoutValidation(header.Key, header.Value);
        if (json is not null)
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        // Persist any server-side cookie rotation without ever writing plaintext credentials.
        try { SaveCookies(); } catch { }
        return response;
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


public sealed record CashierCategory(string Slug, string Name);

public sealed record CashierProduct(string Id, string Name, string Brand, string ProductType, long SellingPrice, string CategoryName, string CategorySlug)
{
    public string SellingPriceDisplay => "Rp " + SellingPrice.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("id-ID"));
    public string DisplayLabel => $"{Name} — {(SellingPrice > 0 ? SellingPriceDisplay : "Harga belum valid")}" + (string.IsNullOrWhiteSpace(Brand) ? "" : $" • {Brand}") + (string.IsNullOrWhiteSpace(ProductType) ? "" : $" • {ProductType}") + (string.IsNullOrWhiteSpace(CategoryName) ? "" : $" • {CategoryName}");
}

public sealed record CashierHistoryRow(string Id, string CreatedAt, string ProductName, string Destination, long SellingPrice, string PaymentMethod, string Status, string ProviderSerial, string ProviderReference, string ProviderMessage)
{
    public string Username => PaymentMethod == "member_wallet" ? "Saldo Member" : PaymentMethod == "cash" ? "Tunai" : PaymentMethod;
    public string SellingPriceDisplay => "Rp " + SellingPrice.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("id-ID"));
}


public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Limit, int Offset, IReadOnlyList<CashierCategory>? Categories = null)
{
    public int CurrentPage => Limit <= 0 ? 1 : (Offset / Limit) + 1;
    public int TotalPages => Limit <= 0 ? 0 : (int)Math.Ceiling(Total / (double)Limit);
    public bool HasPreviousPage => Offset > 0;
    public bool HasNextPage => Offset + Items.Count < Total;
    public int NextOffset => HasNextPage ? Offset + Limit : Offset;
    public int PreviousOffset => Math.Max(0, Offset - Limit);
    public string PageLabel => TotalPages == 0 ? "Halaman 0 dari 0" : $"Halaman {CurrentPage} dari {TotalPages}";
}

public sealed record CashierAdminSale(string Id, string CashierId, string CashierName, string CashierUsername, string CreatedAt, string ProductName, string Destination, string PaymentMethod, long SellingPrice, long Profit, string Status, string ProviderSerial, string ProviderReference)
{
    public string SellingPriceDisplay => "Rp " + SellingPrice.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("id-ID"));
    public string ProfitDisplay => "Rp " + Profit.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("id-ID"));
    public string PaymentLabel => PaymentMethod == "member_wallet" ? "Saldo Member" : PaymentMethod == "cash" ? "Tunai" : PaymentMethod;
}
