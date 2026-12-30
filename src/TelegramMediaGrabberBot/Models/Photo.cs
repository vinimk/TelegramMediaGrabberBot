using System.Text.Json.Serialization;

namespace TelegramMediaGrabberBot.Models;

public record Photo
{
    [JsonPropertyName("url")] public string? Url { get; set; }
}
