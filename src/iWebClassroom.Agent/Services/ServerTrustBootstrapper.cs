using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;
using IWebClassroom.Agent.Localization;
using IWebClassroom.Contracts;

namespace IWebClassroom.Agent.Services;

public sealed class ServerTrustBootstrapper
{
    public async Task<Uri> EnsureTrustedAsync(Uri configuredServer, CancellationToken cancellationToken)
        => await EnsureTrustedAsync(configuredServer, _ => { }, cancellationToken);

    public async Task<Uri> EnsureTrustedAsync(Uri configuredServer, string enrollmentCode, CancellationToken cancellationToken)
        => await EnsureTrustedAsync(configuredServer, request => request.Headers.Add("X-Enrollment-Code", enrollmentCode), cancellationToken);

    public async Task<Uri> EnsureTrustedAsync(
        Uri configuredServer,
        Guid agentId,
        string agentToken,
        CancellationToken cancellationToken) =>
        await EnsureTrustedAsync(configuredServer, request =>
        {
            request.Headers.Add(HubProtocol.AgentIdHeader, agentId.ToString());
            request.Headers.Add(HubProtocol.AgentTokenHeader, agentToken);
        }, cancellationToken);

    public async Task<Uri> EnsureTrustedForRoomAsync(
        Uri configuredServer,
        string handoffToken,
        CancellationToken cancellationToken) =>
        await EnsureTrustedAsync(configuredServer, request =>
        {
            request.Headers.Add("X-Room-Handoff", handoffToken);
        }, cancellationToken);

    private static async Task<Uri> EnsureTrustedAsync(
        Uri configuredServer,
        Action<HttpRequestMessage> authorize,
        CancellationToken cancellationToken)
    {
        var secureServer = SecureServerUri(configuredServer);
        if (await HasPubliclyTrustedCertificateAsync(secureServer, cancellationToken))
        {
            return secureServer;
        }

        var bootstrapServer = new UriBuilder(secureServer)
        {
            Scheme = Uri.UriSchemeHttp,
            Port = secureServer.IsDefaultPort ? 80 : 7080
        }.Uri;

        using var client = new HttpClient { BaseAddress = bootstrapServer, Timeout = TimeSpan.FromSeconds(15) };
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/certificate/root");
        authorize(request);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/pkix-cert"));
        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(response.StatusCode switch
            {
                System.Net.HttpStatusCode.Unauthorized => AgentStrings.EnrollmentInvalid,
                _ => AgentStrings.CertificateBootstrapFailed
            });
        }

        var certificateBytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        using var certificate = X509CertificateLoader.LoadCertificate(certificateBytes);
        var constraints = certificate.Extensions.OfType<X509BasicConstraintsExtension>().FirstOrDefault();
        if (constraints is null || !constraints.CertificateAuthority ||
            !certificate.Subject.Contains("iWebClassroom Local School CA", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(AgentStrings.InvalidServerCertificate);
        }

        using var store = new X509Store(StoreName.Root, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadWrite);
        var existing = store.Certificates.Find(X509FindType.FindByThumbprint, certificate.Thumbprint, false);
        if (existing.Count == 0)
        {
            store.Add(certificate);
        }

        return secureServer;
    }

    private static async Task<bool> HasPubliclyTrustedCertificateAsync(Uri secureServer, CancellationToken cancellationToken)
    {
        try
        {
            using var client = new HttpClient { BaseAddress = secureServer, Timeout = TimeSpan.FromSeconds(8) };
            using var response = await client.GetAsync("/health", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    private static Uri SecureServerUri(Uri configuredServer)
    {
        var builder = new UriBuilder(configuredServer)
        {
            Scheme = Uri.UriSchemeHttps,
            Port = configuredServer.IsDefaultPort
                ? configuredServer.Scheme == Uri.UriSchemeHttp ? 7443 : 443
                : configuredServer.Port == 7080 ? 7443 : configuredServer.Port
        };
        return builder.Uri;
    }
}
