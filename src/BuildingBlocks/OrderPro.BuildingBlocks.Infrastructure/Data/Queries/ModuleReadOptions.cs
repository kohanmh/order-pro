namespace OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

#pragma warning disable S2326 // Each module has distinct DI options.
internal sealed record ModuleReadOptions<TModule>(
    string ModuleName,
    string Schema,
    int CommandTimeoutSeconds,
    int SlowQueryMilliseconds,
    DbConnectionFactory? DedicatedConnectionFactory);
#pragma warning restore S2326
