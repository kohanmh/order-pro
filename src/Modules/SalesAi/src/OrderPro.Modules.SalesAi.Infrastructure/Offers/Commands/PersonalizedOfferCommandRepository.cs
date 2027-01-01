using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.SalesAi.Infrastructure.Database;

namespace OrderPro.Modules.SalesAi.Infrastructure.Offers.Commands;

internal sealed class PersonalizedOfferCommandRepository(CommandRepositoryContext<SalesAiDbContext> context) : GenericCommandRepository<PersonalizedOffer, Guid, SalesAiDbContext>(context), IPersonalizedOfferCommandRepository
{
    public Task<int> CountOffersForCustomerOnUtcDateAsync(Guid customerId, DateTime utcDayStart, DateTime utcDayEnd, CancellationToken cancellationToken) => CountAsync(item => item.CustomerId == customerId && item.CreatedAtUtc >= utcDayStart && item.CreatedAtUtc < utcDayEnd && item.Status != OfferStatus.Expired, cancellationToken);
}
