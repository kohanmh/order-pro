using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetStoreAccessGrants;

internal sealed record StoreAccessGrantRow(
    Guid? MembershipId,
    Guid CustomerId,
    string CustomerName,
    Guid GrantId,
    Guid StoreId,
    string StoreName);
