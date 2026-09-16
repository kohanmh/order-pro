using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccounts;

public sealed record GetCreditAccountsQuery(Guid? CustomerId, string? Cursor, int? Limit)
    : IQuery<FinancePageResponse<CreditAccountResponse>>;
