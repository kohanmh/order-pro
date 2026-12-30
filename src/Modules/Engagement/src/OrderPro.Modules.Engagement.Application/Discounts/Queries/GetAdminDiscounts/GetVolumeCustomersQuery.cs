using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

public sealed record GetVolumeCustomersQuery(Guid? DiscountId, string? Code, string? Search, int Page)
    : IQuery<AudienceMember[]>;
