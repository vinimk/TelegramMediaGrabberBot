namespace TelegramMediaGrabberBot.IntegrationTests;

public class BlueskyIntegrationTests
{
    [SkipIfFixtureMissing("BLUESKY_TEST_URL")]
    public async Task Bluesky_extracts_media()
    {
        await ProviderIntegrationTestSupport.AssertMediaResultAsync("Bluesky", "BLUESKY_TEST_URL",
            "bsky.app", "www.bsky.app");
    }
}
