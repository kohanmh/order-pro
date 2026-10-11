using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCart;

public sealed record GetAdminCartQuery(Guid Id, string AccessToken) : IQuery<AdminCartDetailResponse>;
