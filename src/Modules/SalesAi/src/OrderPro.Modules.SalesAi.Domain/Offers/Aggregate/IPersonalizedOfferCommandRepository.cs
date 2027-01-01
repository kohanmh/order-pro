using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain.Offers;

public interface IPersonalizedOfferCommandRepository : IGenericCommandRepository<PersonalizedOffer, Guid>
{
    Task<int> CountOffersForCustomerOnUtcDateAsync(Guid customerId, DateTime utcDayStart, DateTime utcDayEnd, CancellationToken cancellationToken);
}
