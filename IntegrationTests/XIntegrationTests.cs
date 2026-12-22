namespace TelegramMediaGrabberBot.IntegrationTests;

public class XIntegrationTests
{
    public static TheoryData<string, string> ProviderFixtures => ProviderIntegrationTestSupport.GetConfiguredFixtures(
        ("X multiple images", "X_TEST_URL"),
        ("X video", "X_VIDEO_TEST_URL"),
        ("X image", "X_IMAGE_TEST_URL"));

    [Theory]
    [MemberData(nameof(ProviderFixtures))]
    public async Task X_extracts_media(string provider, string fixtureVariable)
    {
        await ProviderIntegrationTestSupport.AssertMediaResultAsync(provider, fixtureVariable, "x.com", "www.x.com");
    }

    public static TheoryData<string, string> TextFixtures => ProviderIntegrationTestSupport.GetConfiguredFixtures(
        ("X post", "X_POST_TEST_URL"));

    [Theory]
    [MemberData(nameof(TextFixtures))]
    public async Task X_extracts_text_post(string provider, string fixtureVariable)
    {
        await ProviderIntegrationTestSupport.AssertTextResultAsync(provider, fixtureVariable, "x.com", "www.x.com");
    }
}
