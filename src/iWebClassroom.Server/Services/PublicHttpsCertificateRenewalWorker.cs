using IWebClassroom.Server.Security;

namespace IWebClassroom.Server.Services;

public sealed class PublicHttpsCertificateRenewalWorker(
    PublicHttpsCertificateProvider certificates,
    ILogger<PublicHttpsCertificateRenewalWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(30));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                if (certificates.RefreshIfRequired())
                {
                    logger.LogInformation("The public HTTPS certificate was reloaded after renewal.");
                }
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "The public HTTPS certificate could not be reloaded.");
            }
        }
    }
}
