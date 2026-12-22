using System.Text.Json.Serialization;

namespace TelegramMediaGrabberBot.DataStructures;

public record FxMedia
{
    [JsonPropertyName("photos")] public List<Photo>? Photos { get; set; }

    [JsonPropertyName("videos")] public List<Video>? Videos { get; set; }
}