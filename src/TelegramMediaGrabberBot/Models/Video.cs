using System.Text.Json.Serialization;

namespace TelegramMediaGrabberBot.Models;

public record Video
{
    [JsonPropertyName("url")] public string? Url { get; set; }
}
