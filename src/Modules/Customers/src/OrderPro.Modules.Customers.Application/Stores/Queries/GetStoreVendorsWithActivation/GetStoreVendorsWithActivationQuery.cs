using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorsWithActivation;

public sealed record GetStoreVendorsWithActivationQuery(Guid StoreId, string SearchTerm = "")
    : IQuery<IReadOnlyList<StoreVendorWithActivationResponse>>;
