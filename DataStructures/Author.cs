using System.Text.Json.Serialization;

namespace TelegramMediaGrabberBot.DataStructures;

public record Author
{
    [JsonPropertyName("name")] public string? Name { get; set; }
}
