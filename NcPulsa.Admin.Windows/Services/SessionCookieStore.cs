using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NcPulsa.Admin.Windows.Services;

/// <summary>
/// Persists only the server-issued HttpOnly session cookie, protected with
/// Windows DPAPI for the current Windows user. Passwords are never stored.
/// </summary>
internal static class SessionCookieStore
{
    private static readonly Uri ApiUri = new("https://ncpulsa-api.ncpulsa.workers.dev/");
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("NcPulsa.Admin.Windows.Session.v1");
    private static readonly string StorePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NcPulsa", "AdminWindows", "session.dat");

    private sealed record StoredCookie(
        string Name, string Value, string Domain, string Path,
        DateTime ExpiresUtc, bool Secure, bool HttpOnly);

    public static void Save(CookieCollection cookies)
    {
        var hostCookies = cookies.Cast<Cookie>()
            .Where(c => c.Domain.TrimStart('.').Equals(ApiUri.Host, StringComparison.OrdinalIgnoreCase)
                || ApiUri.Host.EndsWith("." + c.Domain.TrimStart('.'), StringComparison.OrdinalIgnoreCase))
            .Select(c => new StoredCookie(c.Name, c.Value, c.Domain, c.Path,
                c.Expires == DateTime.MinValue ? DateTime.MinValue : c.Expires.ToUniversalTime(),
                c.Secure, c.HttpOnly))
            .ToArray();

        if (hostCookies.Length == 0)
            throw new InvalidOperationException("Server tidak memberikan cookie sesi yang dapat disimpan.");

        var plain = JsonSerializer.SerializeToUtf8Bytes(hostCookies);
        var protectedBytes = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
        var directory = Path.GetDirectoryName(StorePath)!;
        Directory.CreateDirectory(directory);
        var tempPath = StorePath + ".tmp";
        File.WriteAllBytes(tempPath, protectedBytes);
        File.Move(tempPath, StorePath, true);
        CryptographicOperations.ZeroMemory(plain);
    }

    public static bool Restore(CookieContainer container)
    {
        if (!File.Exists(StorePath)) return false;

        try
        {
            var protectedBytes = File.ReadAllBytes(StorePath);
            var plain = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
            try
            {
                var stored = JsonSerializer.Deserialize<StoredCookie[]>(plain) ?? Array.Empty<StoredCookie>();
                var restored = 0;
                foreach (var item in stored)
                {
                    if (string.IsNullOrWhiteSpace(item.Name) || string.IsNullOrWhiteSpace(item.Value)) continue;
                    if (!(item.Domain.TrimStart('.').Equals(ApiUri.Host, StringComparison.OrdinalIgnoreCase)
                        || ApiUri.Host.EndsWith("." + item.Domain.TrimStart('.'), StringComparison.OrdinalIgnoreCase))) continue;
                    if (item.ExpiresUtc != DateTime.MinValue && item.ExpiresUtc <= DateTime.UtcNow) continue;

                    var cookie = new Cookie(item.Name, item.Value, string.IsNullOrWhiteSpace(item.Path) ? "/" : item.Path, item.Domain)
                    {
                        Secure = item.Secure,
                        HttpOnly = item.HttpOnly
                    };
                    if (item.ExpiresUtc != DateTime.MinValue) cookie.Expires = item.ExpiresUtc.ToLocalTime();
                    container.Add(ApiUri, cookie);
                    restored++;
                }
                return restored > 0;
            }
            finally { CryptographicOperations.ZeroMemory(plain); }
        }
        catch
        {
            Clear();
            return false;
        }
    }

    public static void Clear()
    {
        try { if (File.Exists(StorePath)) File.Delete(StorePath); }
        catch { /* A stale protected session is harmless; the server remains authoritative. */ }
    }
}
