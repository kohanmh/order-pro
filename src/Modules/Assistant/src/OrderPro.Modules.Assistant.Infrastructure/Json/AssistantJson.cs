using System.Text.Json;

namespace OrderPro.Modules.Assistant.Infrastructure.Json;

internal static class AssistantJson
{
    internal static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
}
