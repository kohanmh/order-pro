using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.SalesAi.Infrastructure.Database;

namespace OrderPro.Modules.SalesAi.Infrastructure.Offers.Commands;

internal sealed class PersonalizedOfferEventCommandRepository(CommandRepositoryContext<SalesAiDbContext> context) : GenericCommandRepository<PersonalizedOfferEvent, Guid, SalesAiDbContext>(context), IPersonalizedOfferEventCommandRepository
{
    public async Task DeleteForOfferAsync(Guid offerId, CancellationToken cancellationToken) => RemoveRelatedRange(await LoadAsync(item => item.OfferId == offerId, cancellationToken));
}
