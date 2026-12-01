using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.IsVendorAssignedToStore;

public sealed record IsVendorAssignedToStoreQuery(Guid StoreId, Guid VendorId) : IQuery<bool>;
