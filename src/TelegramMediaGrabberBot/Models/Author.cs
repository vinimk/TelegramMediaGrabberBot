using System.Text.Json.Serialization;

namespace TelegramMediaGrabberBot.Models;

public record Author
{
    [JsonPropertyName("name")] public string? Name { get; set; }
}
