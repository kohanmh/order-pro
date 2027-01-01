namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.GetOffer;

public interface IGetOfferQueryRepository
{
    Task<GetOfferRow?> ReadAsync(GetOfferQuery request, CancellationToken cancellationToken);
}
