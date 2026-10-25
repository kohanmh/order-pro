using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

public interface IDiscountAdminPersistence
{
    Task<Result> ApplyAdminUpdateAsync(Discount discount, CancellationToken cancellationToken = default);
}
