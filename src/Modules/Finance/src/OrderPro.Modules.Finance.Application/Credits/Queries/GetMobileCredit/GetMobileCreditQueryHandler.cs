using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccountById;
using OrderPro.Modules.Finance.Domain.CreditAccounts;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetMobileCredit;

internal sealed class GetMobileCreditQueryHandler(
    ICustomerStoreAccessApi customers,
    IGetCreditAccountByIdReadRepository accounts)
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

        CreditAccountResponse? account = await accounts.FindByCustomerAsync(request.CustomerId, cancellationToken);
        return account ?? new CreditAccountResponse(Guid.Empty, request.CustomerId, 0, 0, 0, 0);
    }
}
