using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;

internal sealed class ListOffersQueryHandler(ISalesAiRepository store) : IQueryHandler<ListOffersQuery, IReadOnlyList<ListedOffer>>
{
    public async Task<Result<IReadOnlyList<ListedOffer>>> Handle(ListOffersQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<PersonalizedOffer> rows = await store.ListOffersAsync(cancellationToken);
        return rows.Select(item => new ListedOffer(item.Id, item.CustomerId, item.ProductId, item.Amount, item.Status.ToString(), item.ApprovalStatus.ToString())).ToArray();
    }
}
