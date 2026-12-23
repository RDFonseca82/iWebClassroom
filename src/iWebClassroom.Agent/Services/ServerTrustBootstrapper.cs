using IWebClassroom.Agent.Localization;

namespace IWebClassroom.Agent.Services;

public sealed class ServerTrustBootstrapper
{
    public async Task<Uri> EnsureTrustedAsync(Uri configuredServer, CancellationToken cancellationToken)
    {
        var server = SecureServerUri(configuredServer);
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = server,
            Timeout = TimeSpan.FromSeconds(15)
        };
        try
        {
            using var response = await client.GetAsync("/health", HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            return server;
        }
        catch (HttpRequestException ex) when (ex.HttpRequestError == HttpRequestError.SecureConnectionError)
        {
            throw new InvalidOperationException(AgentStrings.CertificateBootstrapFailed, ex);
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
