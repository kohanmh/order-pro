namespace OrderPro.Modules.Ordering.PublicApi;

public sealed record OrderingRouteLookup(
    Guid Id,
    string Status,
    IReadOnlyList<Guid> OrderIds);
