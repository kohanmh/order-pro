using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminReturn;

public sealed record GetAdminReturnQuery(Guid ReturnId) : IQuery<AdminReturnDetailResponse>;
