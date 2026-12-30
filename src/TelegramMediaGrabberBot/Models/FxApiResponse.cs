using System.Text.Json.Serialization;

namespace TelegramMediaGrabberBot.Models;

public record FxApiResponse
{
    [JsonPropertyName("tweet")] public XPost? Post { get; set; }
}
