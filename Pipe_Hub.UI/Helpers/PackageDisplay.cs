namespace Pipe_Hub.UI.Helpers;

internal static class PackageDisplay
{
    internal static string Size(long bytes) => bytes >= 1048576
        ? $"{bytes / 1048576d:N1} MiB" : $"{Math.Max(1, (bytes + 1023) / 1024):N0} KiB";
}
