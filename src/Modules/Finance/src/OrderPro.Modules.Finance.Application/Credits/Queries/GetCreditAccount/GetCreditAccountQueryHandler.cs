using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Customers;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccount;

internal sealed class GetCreditAccountQueryHandler(
    ICustomerFinancialAccessClient access,
    ICreditAccountRepository accounts)
    : IQueryHandler<GetCreditAccountQuery, CreditAccountResponse>
{
    public async Task<Result<CreditAccountResponse>> Handle(
        GetCreditAccountQuery request,
        CancellationToken cancellationToken)
    {
        if (!await access.CanAccessAsync(request.CustomerId, request.AccessToken, cancellationToken))
        {
            return Result.Failure<CreditAccountResponse>(CreditErrors.AccountNotFound);
        }

        CreditAccount? account = await accounts.GetByCustomerIdAsync(request.CustomerId, cancellationToken);
        return account is null
            ? Result.Failure<CreditAccountResponse>(CreditErrors.AccountNotFound)
            : CreditMappings.Account(account);
    }
}
