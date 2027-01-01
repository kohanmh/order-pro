namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranchMappings;

public sealed record GetStoreVendorBranchMappingsQuery(Guid StoreId)
    : IQuery<IReadOnlyList<StoreVendorBranchMappingResponse>>;
