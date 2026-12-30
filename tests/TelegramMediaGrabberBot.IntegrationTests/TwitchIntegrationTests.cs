namespace TelegramMediaGrabberBot.IntegrationTests;

public class TwitchIntegrationTests
{
    [SkipIfFixtureMissing("TWITCH_CLIP_TEST_URL")]
    public async Task Twitch_extracts_media()
    {
        await ProviderIntegrationTestSupport.AssertMediaResultAsync("Twitch clips", "TWITCH_CLIP_TEST_URL",
            "clips.twitch.tv", "twitch.tv", "www.twitch.tv");
    }
}
