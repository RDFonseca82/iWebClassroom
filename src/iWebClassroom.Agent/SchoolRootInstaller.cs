using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using IWebClassroom.Agent.Configuration;

namespace IWebClassroom.Agent;

internal static class SchoolRootInstaller
{
    internal static int Install() => Install(InstallerPreferences.InstallationAddress(), VerifyWithPlatform);

    private static bool VerifyWithPlatform(string root, string leaf)
    {
        using var platform = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 4096
        };
        using var response = platform.PostAsJsonAsync(
            "https://cloud.iwebclassroom.app/api/v1/agent/verify-local-certificate", new { root, leaf })
            .GetAwaiter().GetResult();
        if (!response.IsSuccessStatusCode) return false;
        using var result = JsonDocument.Parse(response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult());
        return result.RootElement.TryGetProperty("verified", out var value) && value.ValueKind == JsonValueKind.True;
    }

    // Only the production entry point selects the authority. Never accept a verifier supplied by MSI properties.
    internal static int Install(string? address, Func<string, string, bool> verify)
    {
        try
        {
            if (!Uri.TryCreate(address?.Trim().Trim('"'), UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0 || uri.AbsolutePath != "/" ||
                uri.Query.Length != 0 || uri.Fragment.Length != 0) return 2;

            var health = new Uri(uri, "/health");
            using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
            {
                Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 32768
            };
            try
            {
                using var ready = client.GetAsync(health).GetAwaiter().GetResult();
                return ready.IsSuccessStatusCode ? 0 : 3;
            }
            catch (HttpRequestException ex) when (ex.HttpRequestError == HttpRequestError.SecureConnectionError)
            {
                // A fresh workstation may be missing the school's private CA.
            }

            var source = new UriBuilder(uri) { Scheme = "http", Port = uri.IsDefaultPort ? 80 : 7080,
                Path = "/api/v1/certificate/root" };
            var bytes = client.GetByteArrayAsync(source.Uri).GetAwaiter().GetResult();
            using var root = X509CertificateLoader.LoadCertificate(bytes);
            if (!bytes.AsSpan().SequenceEqual(root.RawData) || root.HasPrivateKey ||
                root.Subject != "CN=iWebClassroom Local School CA" || root.Subject != root.Issuer ||
                DateTime.Now < root.NotBefore || DateTime.Now >= root.NotAfter ||
                !root.Extensions.OfType<X509BasicConstraintsExtension>().Any(c => c.CertificateAuthority) ||
                !root.Extensions.OfType<X509KeyUsageExtension>().Any(c => c.KeyUsages.HasFlag(X509KeyUsageFlags.KeyCertSign)))
                return 6;

            // Prove the HTTPS endpoint owns the key, with hostname, validity and server EKU checks.
            // This isolated policy is only for the local CA, which publishes no revocation service.
            var policy = new X509ChainPolicy
            {
                TrustMode = X509ChainTrustMode.CustomRootTrust,
                RevocationMode = X509RevocationMode.NoCheck,
                DisableCertificateDownloads = true
            };
            policy.CustomTrustStore.Add(root);
            policy.ApplicationPolicy.Add(new Oid("1.3.6.1.5.5.7.3.1"));
            string? leaf = null;
            using var local = new HttpClient(new SocketsHttpHandler
            {
                AllowAutoRedirect = false, UseProxy = false,
                SslOptions = new SslClientAuthenticationOptions
                {
                    CertificateChainPolicy = policy,
                    RemoteCertificateValidationCallback = (_, certificate, chain, errors) =>
                    {
                        if (errors != SslPolicyErrors.None || certificate is null || chain is null ||
                            chain.ChainElements.Count != 2 || !chain.ChainElements[1].Certificate.Equals(root)) return false;
                        leaf = certificate.GetCertHashString(HashAlgorithmName.SHA256);
                        return true;
                    }
                }
            }) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 32768 };
            using var check = local.GetAsync(health).GetAwaiter().GetResult();
            if (!check.IsSuccessStatusCode || leaf is null) return 3;
            var digest = root.GetCertHashString(HashAlgorithmName.SHA256);
            if (!verify(digest, leaf)) return 5;

            using var store = new X509Store(StoreName.Root, StoreLocation.LocalMachine);
            store.Open(OpenFlags.ReadWrite | OpenFlags.OpenExistingOnly);
            if (!store.Certificates.Contains(root)) store.Add(root);
            return store.Certificates.Contains(root) ? 0 : 7;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or FormatException
            or CryptographicException or UnauthorizedAccessException or InvalidOperationException or JsonException)
        {
            return 8;
        }
    }
}