using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscount;

public sealed record GetAdminDiscountQuery(
    Guid Id,
    DiscountCategory? Category = null,
    string AccessToken = "") : IQuery<DiscountAdminResponse>;
