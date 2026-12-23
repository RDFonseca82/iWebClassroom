using System.Net.Http;
using System.ServiceProcess;
using IWebClassroom.Agent.Configuration;
using IWebClassroom.Contracts;

namespace IWebClassroom.Agent;

internal static class AgentEntry
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args is ["--install-school-root"])
        {
            Environment.ExitCode = SchoolRootInstaller.Install();
            return;
        }
        if (!Environment.UserInteractive && args.Contains("--presence-service"))
        {
            using var service = new PresenceService();
            ServiceBase.Run(service);
            return;
        }
        App.Main();
    }
}

// Session 0 only reports availability. ClassroomHub belongs to the interactive app.
internal sealed class PresenceService : ServiceBase
{
    private readonly CancellationTokenSource stop = new();
    private Task? worker;

    public PresenceService() => ServiceName = "iWebClassroom.Agent";

    protected override void OnStart(string[] args) =>
        worker = Task.Run(() => ReportAsync(stop.Token));

    protected override void OnStop()
    {
        stop.Cancel();
        try { worker?.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { }
        catch (System.TimeoutException) { }
    }

    private static async Task ReportAsync(CancellationToken cancellation)
    {
        var store = new AgentSettingsStore();
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(10)
        };
        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                var settings = await store.LoadAsync(cancellation);
                if (settings.AgentId != Guid.Empty && !string.IsNullOrWhiteSpace(settings.AgentToken) &&
                    Uri.TryCreate(settings.ServerUrl, UriKind.Absolute, out var server) &&
                    server.Scheme == Uri.UriSchemeHttps)
                {
                    using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(server, "/api/v1/agent/presence"));
                    request.Headers.Add(HubProtocol.AgentIdHeader, settings.AgentId.ToString());
                    request.Headers.Add(HubProtocol.AgentTokenHeader, settings.AgentToken);
                    using var response = await client.SendAsync(request, cancellation);
                    response.EnsureSuccessStatusCode();
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException
                or System.Text.Json.JsonException or System.Security.Cryptography.CryptographicException
                or System.ComponentModel.Win32Exception or OperationCanceledException or FormatException)
            {
                // Retry after network loss, enrollment or replacement of the machine settings.
            }
            await Task.Delay(TimeSpan.FromSeconds(25), cancellation);
        }
    }
}