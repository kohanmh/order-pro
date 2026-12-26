using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Finance.Domain.CreditAccounts;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetMobileCredit;

internal sealed class GetMobileCreditQueryHandler(
    ICustomerStoreAccessApi customers,
    ICreditAccountRepository accounts)
    : IQueryHandler<GetMobileCreditQuery, CreditAccountResponse>
{
    public async Task<Result<CreditAccountResponse>> Handle(
        GetMobileCreditQuery request,
        CancellationToken cancellationToken)
    {
        if (request.CustomerId == Guid.Empty
            || !await customers.CanAccessFinancialScopeAsync(
                request.UserId,
                request.CustomerId,
                cancellationToken))
        {
            return Result.Failure<CreditAccountResponse>(CreditErrors.AccountNotFound);
        }

        CreditAccount? account = await accounts.GetByCustomerIdAsync(request.CustomerId, cancellationToken);
        return account is null
            ? new CreditAccountResponse(Guid.Empty, request.CustomerId, 0, 0, 0, 0)
            : CreditMappings.Account(account);
    }
}
