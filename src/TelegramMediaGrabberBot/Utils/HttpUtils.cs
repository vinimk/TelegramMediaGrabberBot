namespace TelegramMediaGrabberBot.Utils;

public static class HttpUtils
{
    private static readonly HttpClient HttpClient = CreateHttpClient();

    public static Task<Stream> GetStreamFromUrlAsync(Uri uri, CancellationToken cancellationToken = default)
    {
        return HttpClient.GetStreamAsync(uri, cancellationToken);
    }

    private static HttpClient CreateHttpClient()
    {
        HttpClient client = new();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("curl");
        return client;
    }
}
