using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Methods;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethods;

public sealed record GetOrderMethodsQuery(
    string Kind,
    bool ActiveOnly,
    Guid? VendorBranchId = null,
    string BearerToken = "")
    : IQuery<IReadOnlyList<OrderMethodResponse>>;
