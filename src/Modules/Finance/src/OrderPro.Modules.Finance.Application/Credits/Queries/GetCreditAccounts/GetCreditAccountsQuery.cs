using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccounts;

public sealed record GetCreditAccountsQuery(Guid? CustomerId, string? Cursor, int? Limit, string SearchTerm = "")
    : IQuery<FinancePageResponse<CreditAccountResponse>>;
