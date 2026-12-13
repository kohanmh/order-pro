namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetMyStores;

public sealed record MyStoreResponse(
    Guid Id, string Name, string Address, string PostalCode, bool IsActive, decimal? Latitude, decimal? Longitude)
{
    public IReadOnlyList<MyStoreBranch> CurrentBranches { get; init; } = [];
}

public sealed record MyStoreBranch(Guid Id, string Name, string VendorName, bool IsActive);
