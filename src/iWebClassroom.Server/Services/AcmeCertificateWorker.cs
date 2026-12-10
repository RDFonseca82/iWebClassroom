using System.Net.Mail;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Certes;
using Certes.Acme;
using IWebClassroom.Server.Configuration;
using IWebClassroom.Server.Security;
using Microsoft.Extensions.Options;
using Microsoft.Win32;

namespace IWebClassroom.Server.Services;

public sealed class AcmeCertificateWorker(
    IOptionsMonitor<CloudNodeOptions> options,
    AcmeHttpChallengeStore challenges,
    PublicHttpsCertificateProvider certificates,
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<AcmeCertificateWorker> logger) : BackgroundService
{
    private const string CertificateFriendlyNamePrefix = "iWebClassroom ACME";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        var retryDelay = TimeSpan.FromHours(1);

        while (!stoppingToken.IsCancellationRequested)
        {
            var current = options.CurrentValue;
            try
            {
                if (!current.Enabled || !current.AcmeEnabled)
                {
                    return;
                }

                await EnsureCertificateAsync(current, stoppingToken);
                retryDelay = TimeSpan.FromHours(1);
                await Task.Delay(
                    TimeSpan.FromHours(Math.Clamp(current.AcmeCheckIntervalHours, 1, 24)),
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Automatic ACME certificate issuance or renewal failed for {Hostname}. Confirm public DNS and that TCP port 80 reaches this Cloud server.",
                    current.PublicHostname);
                await Task.Delay(retryDelay, stoppingToken);
                retryDelay = TimeSpan.FromHours(Math.Min(retryDelay.TotalHours * 2, 6));
            }
        }
    }

    private async Task EnsureCertificateAsync(CloudNodeOptions current, CancellationToken cancellationToken)
    {
        var hostname = current.PublicHostname.Trim().TrimEnd('.');
        if (Uri.CheckHostName(hostname) != UriHostNameType.Dns)
        {
            throw new InvalidOperationException("CloudNode:PublicHostname must be a valid public DNS name.");
        }

        if (!MailAddress.TryCreate(current.AcmeEmail.Trim(), out var contact))
        {
            throw new InvalidOperationException("CloudNode:AcmeEmail must contain a valid contact email address.");
        }

        var renewBefore = TimeSpan.FromDays(Math.Clamp(current.AcmeRenewBeforeDays, 7, 45));
        var activeCertificate = certificates.Current;
        if (activeCertificate is not null &&
            activeCertificate.NotAfter.ToUniversalTime() > DateTime.UtcNow.Add(renewBefore))
        {
            return;
        }

        logger.LogInformation(
            activeCertificate is null
                ? "Requesting the first public ACME certificate for {Hostname}."
                : "Renewing the public ACME certificate for {Hostname}; the current certificate expires at {ExpiresAt}.",
            hostname,
            activeCertificate?.NotAfter.ToUniversalTime());

        var acmeDirectory = new Uri(current.AcmeDirectoryUrl, UriKind.Absolute);
        var accountDirectory = Path.Combine(ResolveDataDirectory(), "acme");
        Directory.CreateDirectory(accountDirectory);
        var accountKeyPath = Path.Combine(accountDirectory, "account-key.pem");

        AcmeContext acme;
        if (File.Exists(accountKeyPath))
        {
            var accountKey = KeyFactory.FromPem(await File.ReadAllTextAsync(accountKeyPath, cancellationToken));
            acme = new AcmeContext(acmeDirectory, accountKey);
            await acme.Account();
        }
        else
        {
            acme = new AcmeContext(acmeDirectory);
            await acme.NewAccount(contact.Address, true);
            await WriteAccountKeyAsync(accountKeyPath, acme.AccountKey.ToPem(), cancellationToken);
        }

        var order = await acme.NewOrder(new[] { hostname });
        var authorization = (await order.Authorizations()).Single();
        var challenge = await authorization.Http()
            ?? throw new InvalidOperationException("The ACME server did not offer an HTTP-01 challenge.");
        var token = challenge.Token
            ?? throw new InvalidOperationException("The ACME HTTP-01 challenge did not include a token.");
        var keyAuthorization = challenge.KeyAuthz
            ?? throw new InvalidOperationException("The ACME HTTP-01 challenge did not include a key authorization.");

        challenges.Set(token, keyAuthorization, TimeSpan.FromMinutes(20));
        try
        {
            await challenge.Validate();
            var certificateKey = KeyFactory.NewKey(KeyAlgorithm.ES256);
            var chain = await order.Generate(
                new CsrInfo
                {
                    CountryName = "PT",
                    Organization = "iWebClassroom",
                    CommonName = hostname
                },
                certificateKey,
                retryCount: 60);
            var pfxPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
            var thumbprint = InstallCertificate(chain.ToPfx(certificateKey).Build(
                $"{CertificateFriendlyNamePrefix} {hostname}",
                pfxPassword),
                pfxPassword,
                hostname);
            PersistSelectedThumbprint(thumbprint);
            certificates.RefreshIfRequired(thumbprint);
            if (!string.Equals(certificates.Current?.Thumbprint, thumbprint, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("The issued ACME certificate was installed but could not be activated.");
            }

            logger.LogInformation(
                "The public ACME certificate for {Hostname} is active with thumbprint {Thumbprint} and expires at {ExpiresAt}.",
                hostname,
                thumbprint,
                certificates.Current?.NotAfter.ToUniversalTime());
        }
        finally
        {
            challenges.Remove(token);
        }
    }

    private static string InstallCertificate(byte[] pfx, string password, string hostname)
    {
        try
        {
            var collection = X509CertificateLoader.LoadPkcs12Collection(
                pfx,
                password,
                X509KeyStorageFlags.MachineKeySet | X509KeyStorageFlags.PersistKeySet);
            try
            {
                var leaf = collection.OfType<X509Certificate2>().Single(certificate => certificate.HasPrivateKey);
                if (!string.Equals(
                        leaf.GetNameInfo(X509NameType.DnsName, forIssuer: false),
                        hostname,
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("The issued ACME certificate does not match the configured public hostname.");
                }

                leaf.FriendlyName = $"{CertificateFriendlyNamePrefix} {hostname}";
                using (var personalStore = new X509Store(StoreName.My, StoreLocation.LocalMachine))
                {
                    personalStore.Open(OpenFlags.ReadWrite);
                    personalStore.Add(leaf);
                }

                using var intermediateStore = new X509Store(StoreName.CertificateAuthority, StoreLocation.LocalMachine);
                intermediateStore.Open(OpenFlags.ReadWrite);
                foreach (var intermediate in collection.OfType<X509Certificate2>()
                             .Where(certificate => !certificate.HasPrivateKey &&
                                                   !string.Equals(certificate.Subject, certificate.Issuer, StringComparison.Ordinal)))
                {
                    intermediateStore.Add(intermediate);
                }

                return leaf.Thumbprint;
            }
            finally
            {
                foreach (var certificate in collection.OfType<X509Certificate2>())
                {
                    certificate.Dispose();
                }
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pfx);
        }
    }

    private static void PersistSelectedThumbprint(string thumbprint)
    {
        using var localMachine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = localMachine.CreateSubKey(@"SOFTWARE\iWebClassroom\CloudServer", writable: true)
            ?? throw new InvalidOperationException("The Cloud Server registry configuration could not be opened.");
        key.SetValue("CertificateThumbprint", thumbprint, RegistryValueKind.String);
    }

    private async Task WriteAccountKeyAsync(string path, string pem, CancellationToken cancellationToken)
    {
        var temporaryPath = path + ".tmp";
        await File.WriteAllTextAsync(temporaryPath, pem, cancellationToken);
        File.Move(temporaryPath, path, overwrite: true);
    }

    private string ResolveDataDirectory()
    {
        var configured = configuration["Classroom:DataDirectory"] ?? "data";
        return Path.IsPathRooted(configured)
            ? configured
            : Path.Combine(environment.ContentRootPath, configured);
    }
}
