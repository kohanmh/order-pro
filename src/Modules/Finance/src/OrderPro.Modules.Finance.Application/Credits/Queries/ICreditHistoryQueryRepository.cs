using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Finance.Application.Credits.Queries;

internal interface ICreditHistoryQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<CreditLedgerResponse>> LedgerAsync(Guid? customerId, string? search, Guid after, int take, CancellationToken cancellationToken);
    Task<IReadOnlyList<CreditReservationResponse>> ReservationsAsync(Guid? accountId, string? status, string? search, Guid after, int take, CancellationToken cancellationToken);
}
