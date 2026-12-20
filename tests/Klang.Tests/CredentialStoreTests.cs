using System.Text;
using Klang.Core;
using Klang.Storage;
using Klang.WindowsIntegration;
using Xunit;

namespace Klang.Tests;

public sealed class CredentialStoreTests
{
    [Fact]
    public void AStoredSecretIsEncryptedAtRestAndRoundTrips()
    {
        var directory = Path.Combine(Path.GetTempPath(), "klang-credentials-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new DpapiCredentialStore(directory);
            const string secret = "gsk_plaintext_must_not_appear";
            Assert.False(store.Has(ProviderCredential.Groq));
            store.Save(ProviderCredential.Groq, secret);
            Assert.True(store.Has(ProviderCredential.Groq));
            Assert.Equal(secret, store.Load(ProviderCredential.Groq));

            var file = Assert.Single(Directory.GetFiles(directory, "*", SearchOption.AllDirectories));
            Assert.DoesNotContain(secret, Encoding.UTF8.GetString(File.ReadAllBytes(file)));

            // The key lives only in the DPAPI file, never in the settings document.
            var settingsDirectory = Path.Combine(directory, "settings");
            new SettingsStore(settingsDirectory).Save(new AppSettings());
            Assert.DoesNotContain(secret, File.ReadAllText(Path.Combine(settingsDirectory, "settings.json")));

            store.Delete(ProviderCredential.Groq);
            Assert.False(store.Has(ProviderCredential.Groq));
            Assert.Null(store.Load(ProviderCredential.Groq));

            // A damaged or foreign file must not look like a stored key.
            var credentialFile = Path.Combine(directory, "credentials", "groq-api-key.bin");
            Directory.CreateDirectory(Path.GetDirectoryName(credentialFile)!);
            File.WriteAllBytes(credentialFile, Encoding.UTF8.GetBytes("not protected"));
            Assert.False(store.Has(ProviderCredential.Groq));
            Assert.Null(store.Load(ProviderCredential.Groq));
        }
        finally { try { if (Directory.Exists(directory)) Directory.Delete(directory, true); } catch (IOException) { } }
    }
}
