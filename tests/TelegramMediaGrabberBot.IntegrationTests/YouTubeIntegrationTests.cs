namespace TelegramMediaGrabberBot.IntegrationTests;

public class YouTubeIntegrationTests
{
    public static TheoryData<string, string> ProviderFixtures => ProviderIntegrationTestSupport.GetConfiguredFixtures(
        ("YouTube Shorts", "YOUTUBE_SHORTS_TEST_URL"));

    [Theory]
    [MemberData(nameof(ProviderFixtures))]
    public async Task YouTube_extracts_media(string provider, string fixtureVariable)
    {
        (string _, Uri uri) = ProviderIntegrationTestSupport.GetFixture(provider, fixtureVariable);
        ProviderIntegrationTestSupport.ValidateHost(provider, uri, "youtube.com", "www.youtube.com");
        Assert.True(uri.AbsolutePath.StartsWith("/shorts/", StringComparison.OrdinalIgnoreCase),
            "The YouTube Shorts URL must use the /shorts/ path.");
        await ProviderIntegrationTestSupport.AssertMediaResultAsync(provider, fixtureVariable,
            "youtube.com", "www.youtube.com");
    }
}
