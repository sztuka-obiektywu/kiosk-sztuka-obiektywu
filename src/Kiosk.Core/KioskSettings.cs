using System.Security.Cryptography;
using System.Text.Json;

namespace Kiosk.Core;

public sealed class KioskSettings
{
    public string HomeUrl { get; set; } = "";
    public List<string> ExtraDomains { get; set; } = [];
    public int IdleMinutes { get; set; } = 5;
    public bool ClearDataOnIdle { get; set; } = true;
    public bool LockWindows { get; set; } = true;
    public int PageScale { get; set; } // percent, 0 = automatic
    public string PasswordHash { get; set; } = "";
    public string PasswordSalt { get; set; } = "";

    public bool HasPassword => PasswordHash.Length > 0;

    public void SetPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        PasswordSalt = Convert.ToBase64String(salt);
        PasswordHash = Convert.ToBase64String(Hash(password, salt));
    }

    public bool VerifyPassword(string password) =>
        HasPassword && CryptographicOperations.FixedTimeEquals(
            Hash(password, Convert.FromBase64String(PasswordSalt)), Convert.FromBase64String(PasswordHash));

    static byte[] Hash(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);

    public static KioskSettings Load(string path)
    {
        try { return JsonSerializer.Deserialize<KioskSettings>(File.ReadAllText(path)) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
