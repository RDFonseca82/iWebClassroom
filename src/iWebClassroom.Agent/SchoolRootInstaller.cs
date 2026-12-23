using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using IWebClassroom.Agent.Configuration;

namespace IWebClassroom.Agent;

internal static class SchoolRootInstaller
{
    // Called at MSI commit under the machine account. Never trust a fingerprint from HTTP.
    internal static int Install()
    {
        try
        {
            var address = InstallerPreferences.InstallationAddress()?.Trim().Trim('"');
            if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)) return 2;
            if (uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0 ||
                uri.AbsolutePath != "/" || uri.Query.Length != 0) return 2;

            using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
            {
                Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 32768
            };
            if (uri.Fragment.Length == 0)
            {
                // A public certificate or a previously provisioned machine needs no new root.
                using var health = client.GetAsync(new Uri(uri, "/health")).GetAwaiter().GetResult();
                return health.IsSuccessStatusCode ? 0 : 3;
            }

            const string prefix = "#sha256=";
            if (!uri.Fragment.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                uri.Fragment.Length != prefix.Length + 64) return 4;
            var expected = Convert.FromHexString(uri.Fragment[prefix.Length..]);
            using var store = new X509Store(StoreName.Root, StoreLocation.LocalMachine);
            store.Open(OpenFlags.ReadWrite | OpenFlags.OpenExistingOnly);
            bool Matches(X509Certificate2 c) => c.GetCertHash(HashAlgorithmName.SHA256).AsSpan().SequenceEqual(expected);
            if (store.Certificates.Cast<X509Certificate2>().Any(Matches)) return 0;

            var source = new UriBuilder(uri) { Scheme = "http", Port = uri.IsDefaultPort ? 80 : 7080,
                Path = "/api/v1/certificate/root", Fragment = "" };
            var bytes = client.GetByteArrayAsync(source.Uri).GetAwaiter().GetResult();
            if (!SHA256.HashData(bytes).AsSpan().SequenceEqual(expected)) return 5;
            using var root = X509CertificateLoader.LoadCertificate(bytes);
            if (!Matches(root) || root.HasPrivateKey || root.Subject != "CN=iWebClassroom Local School CA" ||
                root.Subject != root.Issuer || DateTime.Now < root.NotBefore || DateTime.Now >= root.NotAfter ||
                !root.Extensions.OfType<X509BasicConstraintsExtension>().Any(c => c.CertificateAuthority) ||
                !root.Extensions.OfType<X509KeyUsageExtension>().Any(c => c.KeyUsages.HasFlag(X509KeyUsageFlags.KeyCertSign)))
                return 6;
            store.Add(root);
            return store.Certificates.Cast<X509Certificate2>().Any(Matches) ? 0 : 7;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or FormatException
            or CryptographicException or UnauthorizedAccessException or InvalidOperationException)
        {
            return 8;
        }
    }
}