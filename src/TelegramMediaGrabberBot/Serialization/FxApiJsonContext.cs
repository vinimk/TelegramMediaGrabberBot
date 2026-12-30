using System.Text.Json;
using System.Text.Json.Serialization;
using TelegramMediaGrabberBot.Models;

namespace TelegramMediaGrabberBot.Serialization;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(FxApiResponse))]
internal partial class FxApiJsonContext : JsonSerializerContext
{
}
