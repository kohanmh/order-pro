using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditReservations;

public sealed record GetCreditReservationsQuery(Guid? AccountId, string? Status, string? Cursor, int? Limit)
    : IQuery<FinancePageResponse<CreditReservationResponse>>;
