using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCarts;

public sealed record GetAdminCartsQuery(Guid? CustomerId, string AccessToken) : IQuery<IReadOnlyList<AdminCartResponse>>;
