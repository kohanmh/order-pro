using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

/// <summary>Opt-in normalization for SQL columns using the shared collapsed search representation.</summary>
public sealed record QuerySearchTerm(string Raw)
{
    public string NormalizeCollapsed() => PersianSearchText.NormalizeCollapsed(Raw);
}
