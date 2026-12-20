using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetMyStores;

internal sealed record MyStoreBranchLinkRow(Guid StoreId, Guid VendorId, Guid VendorBranchId);
