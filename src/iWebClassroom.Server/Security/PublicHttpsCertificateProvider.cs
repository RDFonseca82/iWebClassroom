using System.Security.Cryptography.X509Certificates;
using IWebClassroom.Server.Configuration;
using Microsoft.Extensions.Options;

namespace IWebClassroom.Server.Security;

public sealed class PublicHttpsCertificateProvider : IDisposable
{
    private readonly object _gate = new();
    private readonly CloudNodeOptions _options;
    private X509Certificate2? _certificate;

    public PublicHttpsCertificateProvider(IOptions<CloudNodeOptions> options)
    {
        _options = options.Value;
        _certificate = Load();
    }

    public X509Certificate2? Current
    {
        get { lock (_gate) return _certificate; }
    }

    public bool IsAvailable => Current is not null;

    public bool RefreshIfRequired()
    {
        lock (_gate)
        {
            var replacement = Load();
            if (replacement is null)
            {
                return false;
            }

            if (_certificate is not null &&
                string.Equals(_certificate.Thumbprint, replacement.Thumbprint, StringComparison.OrdinalIgnoreCase) &&
                _certificate.NotAfter == replacement.NotAfter)
            {
                replacement.Dispose();
                return false;
            }

            var previous = _certificate;
            _certificate = replacement;
            previous?.Dispose();
            return true;
        }
    }

    private X509Certificate2? Load()
    {
        if (!string.IsNullOrWhiteSpace(_options.CertificatePath) && File.Exists(_options.CertificatePath))
        {
            return X509CertificateLoader.LoadPkcs12FromFile(
                _options.CertificatePath,
                _options.CertificatePassword,
                X509KeyStorageFlags.MachineKeySet | X509KeyStorageFlags.PersistKeySet);
        }

        using var store = new X509Store(StoreName.My, StoreLocation.LocalMachine);
        store.Open(OpenFlags.ReadOnly);
        var now = DateTime.UtcNow;
        var candidates = store.Certificates
            .OfType<X509Certificate2>()
            .Where(item => item.HasPrivateKey && item.NotBefore.ToUniversalTime() <= now && item.NotAfter.ToUniversalTime() > now.AddDays(1));
        if (!string.IsNullOrWhiteSpace(_options.CertificateThumbprint))
        {
            var normalized = _options.CertificateThumbprint.Replace(" ", string.Empty, StringComparison.Ordinal);
            candidates = candidates.Where(item => string.Equals(item.Thumbprint, normalized, StringComparison.OrdinalIgnoreCase));
        }
        else if (!string.IsNullOrWhiteSpace(_options.PublicHostname))
        {
            candidates = candidates.Where(item => string.Equals(
                item.GetNameInfo(X509NameType.DnsName, false),
                _options.PublicHostname,
                StringComparison.OrdinalIgnoreCase));
        }

        var selected = candidates.OrderByDescending(item => item.NotAfter).FirstOrDefault();
        return selected is null ? null : new X509Certificate2(selected);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _certificate?.Dispose();
            _certificate = null;
        }
    }
}
