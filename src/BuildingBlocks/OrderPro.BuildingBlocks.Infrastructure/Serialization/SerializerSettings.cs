using Newtonsoft.Json;

namespace OrderPro.BuildingBlocks.Infrastructure.Serialization;

public static class SerializerSettings
{
    internal static readonly JsonSerializerSettings ExplicitContractReader = new()
    {
        TypeNameHandling = TypeNameHandling.None
    };

    public static readonly JsonSerializerSettings Instance = new()
    {
        TypeNameHandling = TypeNameHandling.All,
        MetadataPropertyHandling = MetadataPropertyHandling.ReadAhead
    };
}
