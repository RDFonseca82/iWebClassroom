namespace IWebClassroom.Server.Configuration;

public sealed class CloudNodeOptions
{
    public bool Enabled { get; init; }

    public string PublicHostname { get; init; } = string.Empty;

    public string PublicBaseUrl { get; init; } = string.Empty;

    public int HttpPort { get; init; } = 80;

    public int HttpsPort { get; init; } = 443;

    public string CertificatePath { get; init; } = string.Empty;

    public string CertificatePassword { get; init; } = string.Empty;

    public string CertificateThumbprint { get; init; } = string.Empty;

    public bool AcmeEnabled { get; init; } = true;

    public string AcmeEmail { get; init; } = string.Empty;

    public string AcmeDirectoryUrl { get; init; } = "https://acme-v02.api.letsencrypt.org/directory";

    public int AcmeRenewBeforeDays { get; init; } = 30;

    public int AcmeCheckIntervalHours { get; init; } = 12;
}
