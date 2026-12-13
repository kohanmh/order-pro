using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Geography;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.SuggestStoreAddress;

internal sealed class SuggestStoreAddressQueryHandler(IStoreAddressLookup lookup)
    : IQueryHandler<SuggestStoreAddressQuery, string>
{
    public Task<Result<string>> Handle(SuggestStoreAddressQuery request, CancellationToken cancellationToken)
    {
        if (request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180)
        {
            return Task.FromResult(Result.Failure<string>(
                Error.Problem("Stores.InvalidCoordinates", "مختصات انتخاب شده معتبر نیست.")));
        }

        return lookup.FindAsync(request.Latitude, request.Longitude, cancellationToken);
    }
}
