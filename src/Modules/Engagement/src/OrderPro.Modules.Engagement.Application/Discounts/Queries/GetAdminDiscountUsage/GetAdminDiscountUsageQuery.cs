using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsages;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsage;

public sealed record GetAdminDiscountUsageQuery(Guid Id, string AccessToken = "")
    : IQuery<DiscountUsageAdminResponse>;
