namespace TelegramMediaGrabberBot.IntegrationTests;

public class InstagramIntegrationTests
{
    public static TheoryData<string, string> ProviderFixtures => ProviderIntegrationTestSupport.GetConfiguredFixtures(
        ("Instagram mixed carousel", "INSTAGRAM_MIXED_CAROUSEL_TEST_URL"),
        ("Instagram single image", "INSTAGRAM_SINGLE_IMAGE_TEST_URL"),
        ("Instagram image carousel", "INSTAGRAM_IMAGE_CAROUSEL_TEST_URL"),
        ("Instagram video carousel", "INSTAGRAM_VIDEO_CAROUSEL_TEST_URL"),
        ("Instagram reel", "INSTAGRAM_TEST_REELS_URL"));

    [Theory]
    [MemberData(nameof(ProviderFixtures))]
    public async Task Instagram_extracts_media(string provider, string fixtureVariable)
    {
        await ProviderIntegrationTestSupport.AssertMediaResultAsync(provider, fixtureVariable,
            "instagram.com", "www.instagram.com");
    }
}
