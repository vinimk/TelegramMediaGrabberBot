namespace TelegramMediaGrabberBot.IntegrationTests;

public class InstagramIntegrationTests
{
    public static TheoryData<string, string> ProviderFixtures => ProviderIntegrationTestSupport.GetConfiguredFixtures(
        ("Instagram post", "INSTAGRAM_TEST_POST_URL"),
        ("Instagram reel", "INSTAGRAM_TEST_REELS_URL"));

    [Theory]
    [MemberData(nameof(ProviderFixtures))]
    public async Task Instagram_extracts_media(string provider, string fixtureVariable)
    {
        await ProviderIntegrationTestSupport.AssertMediaResultAsync(provider, fixtureVariable,
            "instagram.com", "www.instagram.com");
    }
}
