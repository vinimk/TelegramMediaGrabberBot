namespace TelegramMediaGrabberBot.IntegrationTests;

public class FacebookIntegrationTests
{
    [SkipIfFixtureMissing("FACEBOOK_TEST_URL")]
    public async Task Facebook_extracts_media()
    {
        await ProviderIntegrationTestSupport.AssertMediaResultAsync("Facebook", "FACEBOOK_TEST_URL",
            "facebook.com", "www.facebook.com", "fb.watch", "m.facebook.com");
    }
}
