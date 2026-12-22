using System.Text.Json.Serialization;

namespace TelegramMediaGrabberBot.DataStructures;

public record XPost
{
    [JsonPropertyName("text")] public string? Text { get; set; }

    [JsonPropertyName("author")] public Author? Author { get; set; }

    [JsonPropertyName("media")] public FxMedia? Media { get; set; }
}
