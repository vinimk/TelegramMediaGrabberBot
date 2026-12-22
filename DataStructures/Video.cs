using System.Text.Json.Serialization;

namespace TelegramMediaGrabberBot.DataStructures;

public record Video
{
    [JsonPropertyName("url")] public string? Url { get; set; }
}
