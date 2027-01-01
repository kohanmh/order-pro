using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain.Offers;

public interface IPersonalizedOfferEventCommandRepository : IGenericCommandRepository<PersonalizedOfferEvent, Guid>
{
    Task DeleteForOfferAsync(Guid offerId, CancellationToken cancellationToken);
}
