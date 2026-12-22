namespace TelegramMediaGrabberBot.IntegrationTests;

public class TikTokIntegrationTests
{
    public static TheoryData<string, string> ProviderFixtures => ProviderIntegrationTestSupport.GetConfiguredFixtures(
        ("TikTok", "TIKTOK_TEST_URL"));

    [Theory]
    [MemberData(nameof(ProviderFixtures))]
    public async Task TikTok_extracts_media(string provider, string fixtureVariable)
    {
        await ProviderIntegrationTestSupport.AssertMediaResultAsync(provider, fixtureVariable,
            "tiktok.com", "www.tiktok.com", "vm.tiktok.com");
    }
}
