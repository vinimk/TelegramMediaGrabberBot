using System.Text.Json.Serialization;

namespace TelegramMediaGrabberBot.DataStructures;

public record FxApiResponse
{
    [JsonPropertyName("tweet")] public XPost? Post { get; set; }
}
