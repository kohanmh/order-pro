using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;

internal sealed class ModuleOutboxContracts(IReadOnlyDictionary<string, Type> types)
{
    internal static readonly JsonSerializerOptions Serializer = new(JsonSerializerDefaults.Web);
    internal IReadOnlyDictionary<string, Type> Types { get; } = types;
}
