using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLiveLocations;

internal sealed class GetLiveVisitorLocationsQueryHandler(
    IVisitorLocationQueryRepository queries,
    IDateTimeProvider clock)
    : IQueryHandler<GetLiveVisitorLocationsQuery, IReadOnlyList<LiveVisitorLocationResponse>>
{
    public async Task<Result<IReadOnlyList<LiveVisitorLocationResponse>>> Handle(
        GetLiveVisitorLocationsQuery request,
        CancellationToken cancellationToken)
    {
        int activeWithinMinutes = Math.Clamp(request.ActiveWithinMinutes, 1, 60);
        DateTime onlineAfterUtc = clock.UtcNow.AddMinutes(-activeWithinMinutes);
        LiveVisitorLocationResponse[] rows = await queries.GetLiveVisitorLocationsAsync(request, onlineAfterUtc, cancellationToken);
        return rows;
    }
}
