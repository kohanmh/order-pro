using System.Text.Json;

namespace OrderPro.Modules.Assistant.Application.Json;

internal static class AssistantJson
{
    internal static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
}
