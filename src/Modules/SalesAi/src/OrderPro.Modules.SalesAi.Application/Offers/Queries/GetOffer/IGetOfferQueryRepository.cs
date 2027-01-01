using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.GetOffer;

public interface IGetOfferQueryRepository : IQueryRepository
{
    Task<GetOfferRow?> ReadAsync(GetOfferQuery request, CancellationToken cancellationToken);
}
