namespace TelegramMediaGrabberBot.Utils;

public static class TemporaryFileStorage
{
    public static string RootPath { get; } = Path.GetFullPath("tmp");

    public static string CreateDirectory(string name)
    {
        Directory.CreateDirectory(RootPath);
        string path = Path.Combine(RootPath, name);
        Directory.CreateDirectory(path);
        return Path.GetFullPath(path);
    }

    public static string CreateFilePath(string prefix)
    {
        Directory.CreateDirectory(RootPath);
        return Path.Combine(RootPath, $"{prefix}-{Guid.NewGuid():N}");
    }
}
