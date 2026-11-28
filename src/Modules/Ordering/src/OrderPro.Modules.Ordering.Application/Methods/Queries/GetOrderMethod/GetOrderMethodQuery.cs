using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethod;

public sealed record GetOrderMethodQuery(string Kind, Guid Id) : IQuery<OrderMethodDetailResponse>;
