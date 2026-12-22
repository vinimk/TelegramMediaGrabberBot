namespace TelegramMediaGrabberBot.IntegrationTests;

public class ThreadsIntegrationTests
{
    [SkipIfFixtureMissing("THREADS_TEST_URL")]
    public async Task Threads_extracts_media()
    {
        await ProviderIntegrationTestSupport.AssertMediaResultAsync("Threads", "THREADS_TEST_URL",
            "threads.net", "www.threads.net", "threads.com", "www.threads.com");
    }
}
