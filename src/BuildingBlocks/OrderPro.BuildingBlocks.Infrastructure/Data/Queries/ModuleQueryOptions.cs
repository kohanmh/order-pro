using System.Diagnostics.CodeAnalysis;

namespace OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

[SuppressMessage("Major Code Smell", "S2326", Justification = "TModule identifies the options registered for each module in DI.")]
internal sealed record ModuleQueryOptions<TModule>(
    string ModuleName,
    string Schema,
    int CommandTimeoutSeconds,
    int SlowQueryMilliseconds,
    DbConnectionFactory? DedicatedConnectionFactory)
{
    public DbConnectionFactory? PrimaryConnectionFactory { get; init; }
    public bool RequireDedicatedConnection { get; init; }
    public IReadOnlySet<string> PrimaryQueries { get; init; } = new HashSet<string>(StringComparer.Ordinal);
    public IReadOnlySet<(string QueryId, string Parameter)> NormalizedSearchParameters { get; init; } =
        new HashSet<(string, string)>();
}
