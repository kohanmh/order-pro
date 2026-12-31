using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccountById;
using OrderPro.Modules.Finance.Domain.CreditAccounts;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccount;

internal sealed class GetCreditAccountQueryHandler(
    ICustomerStoreAccessApi customers,
    IGetCreditAccountByIdReadRepository accounts)
    : IQueryHandler<GetCreditAccountQuery, CreditAccountResponse>
{
    public async Task<Result<CreditAccountResponse>> Handle(
        GetCreditAccountQuery request,
        CancellationToken cancellationToken)
    {
        if (!await customers.CanAccessFinancialScopeAsync(
                request.UserId,
                request.CustomerId,
                cancellationToken))
        {
            return Result.Failure<CreditAccountResponse>(CreditErrors.AccountNotFound);
        }

        CreditAccountResponse? account = await accounts.FindByCustomerAsync(request.CustomerId, cancellationToken);
        if (account is null)
        {
            return Result.Failure<CreditAccountResponse>(CreditErrors.AccountNotFound);
        }

        return account;
    }
}
