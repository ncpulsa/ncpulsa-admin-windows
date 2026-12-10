using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

namespace NcPulsa.Admin.Windows.Services;

/// <summary>
/// Stores only the server-issued session cookie, encrypted for the current Windows
/// user with DPAPI. The password is never persisted. The server validates the
/// cookie on every application start and can expire or revoke it at any time.
/// </summary>
internal static class SessionCookieStore
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NcPulsa", "Admin");
    private static readonly string FilePath = Path.Combine(Folder, "session.bin");
    private static readonly byte[] Entropy = "NcPulsa.Admin.Windows.Session.v1"u8.ToArray();

    private sealed record CookieData(
        string Name, string Value, string Domain, string Path,
        DateTime Expires, bool Secure, bool HttpOnly);

    public static void Save(IEnumerable<Cookie> cookies)
    {
        var data = cookies.Where(c => !c.Expired && !string.IsNullOrEmpty(c.Value))
            .Select(c => new CookieData(c.Name, c.Value, c.Domain, c.Path,
                c.Expires, c.Secure, c.HttpOnly)).ToArray();
        if (data.Length == 0) { Delete(); return; }

        var plain = JsonSerializer.SerializeToUtf8Bytes(data);
        var encrypted = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
        Directory.CreateDirectory(Folder);
        File.WriteAllBytes(FilePath, encrypted);
        CryptographicOperations.ZeroMemory(plain);
    }

    public static IReadOnlyList<Cookie> Load()
    {
        if (!File.Exists(FilePath)) return Array.Empty<Cookie>();
        var encrypted = File.ReadAllBytes(FilePath);
        var plain = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
        try
        {
            var data = JsonSerializer.Deserialize<CookieData[]>(plain) ?? Array.Empty<CookieData>();
            return data.Where(x => x.Expires == DateTime.MinValue || x.Expires > DateTime.UtcNow)
                .Select(x => new Cookie(x.Name, x.Value, string.IsNullOrWhiteSpace(x.Path) ? "/" : x.Path, x.Domain)
                {
                    Expires = x.Expires,
                    Secure = x.Secure,
                    HttpOnly = x.HttpOnly
                }).ToArray();
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    public static void Delete()
    {
        try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch { }
    }
}
