using System.Text.Json.Serialization;

namespace TelegramMediaGrabberBot.DataStructures;

public record Photo
{
    [JsonPropertyName("url")] public string? Url { get; set; }
}
