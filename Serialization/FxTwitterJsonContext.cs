using System.Text.Json;
using System.Text.Json.Serialization;
using TelegramMediaGrabberBot.DataStructures;

namespace TelegramMediaGrabberBot.Serialization;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(FxTwitterResponse))]
internal partial class FxTwitterJsonContext : JsonSerializerContext
{
}
