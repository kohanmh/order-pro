using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

public interface IDiscountAdminPersistence
{
    Task<Result> ApplyAdminUpdateAsync(Discount discount, CancellationToken cancellationToken = default);
}
