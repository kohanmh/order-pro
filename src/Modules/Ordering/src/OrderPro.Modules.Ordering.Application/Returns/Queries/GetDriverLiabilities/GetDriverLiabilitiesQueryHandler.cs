using OrderPro.Modules.Ordering.Application.Returns.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Application.Returns.Queries.GetDriverLiabilities;

internal sealed class GetDriverLiabilitiesQueryHandler(IReturnsQueryRepository repository)
    : IQueryHandler<GetDriverLiabilitiesQuery, IReadOnlyList<DriverLiabilityResponse>>
{
    public async Task<Result<IReadOnlyList<DriverLiabilityResponse>>> Handle(
        GetDriverLiabilitiesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse(request.Status, true, out DriverLiabilityStatus parsed))
        {
            status = parsed.ToString();
        }

        IReadOnlyList<LiabilityRow> rows = await repository.GetDriverLiabilitiesAsync(request.DriverId, status, cancellationToken);

        return rows.Select(row => new DriverLiabilityResponse(
            row.Id,
            row.DriverId,
            row.RouteId,
            row.OrderLineId,
            row.ProductId,
            row.Quantity,
            row.UnitPriceMinorUnits,
            row.AmountMinorUnits,
            OrderingStatusDisplay.DriverLiabilityReason(row.Reason),
            OrderingStatusDisplay.DriverLiability(row.Status),
            row.Note,
            RowVersionParser.ToBase64(row.RowVersion),
            false)).ToArray();
    }

    internal sealed record LiabilityRow(
        Guid Id,
        Guid DriverId,
        Guid RouteId,
        Guid OrderLineId,
        Guid ProductId,
        int Quantity,
        long UnitPriceMinorUnits,
        long AmountMinorUnits,
        string Reason,
        string Status,
        string Note,
        byte[] RowVersion);
}
