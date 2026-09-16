using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditLedger;

public sealed record GetCreditLedgerQuery(Guid? CustomerId, string? Cursor, int? Limit)
    : IQuery<FinancePageResponse<CreditLedgerResponse>>;
