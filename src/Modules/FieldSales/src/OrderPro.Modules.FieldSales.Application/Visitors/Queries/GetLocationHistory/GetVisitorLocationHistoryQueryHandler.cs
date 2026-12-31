using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLocationHistory;

internal sealed class GetVisitorLocationHistoryQueryHandler(IVisitorLocationQueryRepository queries)
    : IQueryHandler<GetVisitorLocationHistoryQuery, VisitorLocationHistoryResponse>
{
    public async Task<Result<VisitorLocationHistoryResponse>> Handle(
        GetVisitorLocationHistoryQuery request,
        CancellationToken cancellationToken)
    {
        DateTime fromUtc = EnsureUtc(request.FromUtc);
        DateTime toUtc = EnsureUtc(request.ToUtc);
        if (request.VisitorId == Guid.Empty
            || fromUtc == default
            || toUtc <= fromUtc
            || toUtc - fromUtc > TimeSpan.FromDays(31))
        {
            return Result.Failure<VisitorLocationHistoryResponse>(
                VisitorErrors.InvalidLocationHistoryRange);
        }

        int visitorExists = await queries.GetVisitorLocationHistoryOwnerAsync(request, cancellationToken);
        if (visitorExists == 0)
        {
            return Result.Failure<VisitorLocationHistoryResponse>(
                VisitorErrors.NotFound(request.VisitorId));
        }

        VisitorTrackPointResponse[] points = await queries.GetVisitorLocationHistoryRowsAsync(request, fromUtc, toUtc, cancellationToken);

        return VisitorLocationHistoryCalculator.Calculate(
            request.VisitorId,
            fromUtc,
            toUtc,
            points);
    }

    private static DateTime EnsureUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
