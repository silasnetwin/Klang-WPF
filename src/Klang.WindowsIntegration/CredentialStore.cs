using System.Security.Cryptography;
using System.Text;
using Klang.Core;

namespace Klang.WindowsIntegration;

/// <summary>
/// Stores secrets with Windows DPAPI for the current user. The file only contains
/// protected bytes: another Windows account cannot decrypt it, and nothing is ever
/// written in plain text. A damaged file reads as "no secret" instead of crashing.
/// </summary>
public sealed class DpapiCredentialStore(string root) : ICredentialStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Klang.Credentials.v1");

    private string PathFor(string name)
    {
        var safe = new string((name ?? "").Where(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_').ToArray());
        if (safe.Length == 0) throw new ArgumentException("Credential name is empty.", nameof(name));
        return Path.Combine(root, "credentials", safe + ".bin");
    }

    public bool Has(string name)
    {
        try { var path = PathFor(name); return File.Exists(path) && new FileInfo(path).Length > 0; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    public string? Load(string name)
    {
        try
        {
            var path = PathFor(name);
            if (!File.Exists(path)) return null;
            var protectedBytes = File.ReadAllBytes(path);
            var bytes = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or CryptographicException) { return null; }
    }

    public void Save(string name, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        var path = PathFor(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var protectedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(value), Entropy, DataProtectionScope.CurrentUser);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllBytes(temporary, protectedBytes); File.Move(temporary, path, true); }
        finally { try { if (File.Exists(temporary)) File.Delete(temporary); } catch (IOException) { } }
    }

    public void Delete(string name)
    {
        try { var path = PathFor(name); if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
