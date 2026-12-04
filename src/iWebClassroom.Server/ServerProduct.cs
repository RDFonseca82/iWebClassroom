namespace IWebClassroom.Server;

public static class ServerProduct
{
#if IWEBCLASSROOM_CLOUD_NODE
    public const string Flavor = "CloudNode";
    public const string DeploymentMode = "cloud";
    public const string ServiceName = "iWebClassroom.CloudNode";
    public const string DataDirectoryName = "CloudNode";
    public const bool IsCloudNode = true;
#else
    public const string Flavor = "Local";
    public const string DeploymentMode = "local";
    public const string ServiceName = "iWebClassroom.Server";
    public const string DataDirectoryName = "Server";
    public const bool IsCloudNode = false;
#endif
}
