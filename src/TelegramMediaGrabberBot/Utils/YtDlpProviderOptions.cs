namespace TelegramMediaGrabberBot.Utils;

internal sealed record YtDlpProviderOptions(
    string[] UserAgentArguments,
    string[] ContinueOnErrorArguments,
    bool SupportsUsernamePasswordAuthentication,
    bool UsesPlaylistOutputTemplate)
{
    private static readonly YtDlpProviderOptions Default = new(
        ["--add-header", "User-Agent:facebookexternalhit/1.1"], [], true, false);

    private static readonly YtDlpProviderOptions TikTok = new([], [], true, false);

    private static readonly YtDlpProviderOptions Instagram = new(
        ["--add-header", "User-Agent:facebookexternalhit/1.1"],
        ["--ignore-errors", "--no-abort-on-error"], false, true);

    public bool SkipsUsernamePasswordAuthentication => !SupportsUsernamePasswordAuthentication;

    public static YtDlpProviderOptions ForUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            return Default;
        }

        if (IsHostOrSubdomain(uri.Host, "instagram.com") ||
            IsHostOrSubdomain(uri.Host, "ddinstagram.com"))
        {
            return Instagram;
        }

        return IsHostOrSubdomain(uri.Host, "tiktok.com") ? TikTok : Default;
    }

    private static bool IsHostOrSubdomain(string host, string domain) =>
        host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
        host.EndsWith($".{domain}", StringComparison.OrdinalIgnoreCase);
}
