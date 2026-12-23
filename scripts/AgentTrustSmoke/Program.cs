using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using IWebClassroom.Server.Security;
using IWebClassroom.Agent;

using var provider = new ManagedHttpsCertificateProvider(Path.GetTempPath(),Guid.NewGuid().ToString(),"localhost");
using var root = X509CertificateLoader.LoadCertificate(provider.ExportRootCertificate());
var builder = WebApplication.CreateBuilder();
builder.WebHost.ConfigureKestrel(o=>{
    o.Listen(IPAddress.Loopback,7080);
    o.Listen(IPAddress.Loopback,7443,l=>l.UseHttps(provider.Current));
});
await using var app = builder.Build();
app.MapGet("/health",()=>"OK");
app.MapGet("/api/v1/certificate/root",()=>Results.Bytes(root.RawData));
await app.StartAsync();
using var store = new X509Store(StoreName.Root, StoreLocation.LocalMachine);
store.Open(OpenFlags.ReadWrite);
const string url = "https://localhost:7443";
try {
    var denied = SchoolRootInstaller.Install(url,(_,_)=>false);
    if(denied!=5 || store.Certificates.Contains(root)) throw new Exception($"Denial failed {denied}");
    var result = SchoolRootInstaller.Install(url,(r,l)=>r==root.GetCertHashString(HashAlgorithmName.SHA256)
        && l==provider.Current.GetCertHashString(HashAlgorithmName.SHA256));
    if(result!=0 || !store.Certificates.Contains(root)) throw new Exception($"Trust failed {result}");
    using var p = Process.Start("msiexec.exe",$"/i \"{args[0]}\" /qn /norestart SERVERURL={url} /L*v pilot.log")!;
    await p.WaitForExitAsync();
    if(p.ExitCode!=0) throw new Exception($"MSI failed {p.ExitCode}");
} finally {
    if(store.Certificates.Contains(root)) store.Remove(root);
    await app.StopAsync();
}
namespace IWebClassroom.Agent.Configuration {
    internal static class InstallerPreferences { public static string? InstallationAddress()=>null; }
}
