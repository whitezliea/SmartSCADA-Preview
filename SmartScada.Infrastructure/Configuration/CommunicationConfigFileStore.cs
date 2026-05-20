using Microsoft.Extensions.Configuration;

namespace SmartScada.Infrastructure.Configuration;

public sealed class CommunicationConfigFileStore
{
    private readonly IConfiguration configuration;

    public CommunicationConfigFileStore(IConfiguration configuration)
    {
        this.configuration = configuration;
    }

    public string DevicesPath => ResolvePath(
        configuration["ConfigFiles:CommunicationDevices"],
        "config/communication/devices.json");

    public string TagsPath => ResolvePath(
        configuration["ConfigFiles:CommunicationTags"],
        "config/communication/tags.json");

    private static string ResolvePath(string? configuredPath, string fallbackRelativePath)
    {
        var path = string.IsNullOrWhiteSpace(configuredPath)
            ? fallbackRelativePath
            : configuredPath;

        return Path.IsPathRooted(path)
            ? path
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, path));
    }
}
