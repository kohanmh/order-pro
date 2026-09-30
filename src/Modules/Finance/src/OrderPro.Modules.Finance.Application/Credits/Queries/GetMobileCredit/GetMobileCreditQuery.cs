using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Credits;
using OrderPro.Modules.Finance.Application.Abstractions.Customers;
using OrderPro.Modules.Finance.Domain.Credits;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetMobileCredit;

public sealed record GetMobileCreditQuery(Guid CustomerId, string AccessToken) : IQuery<CreditAccountResponse>;

internal sealed class GetMobileCreditQueryHandler(
    ICustomerFinancialAccessClient access,
    ICreditAccountRepository accounts)
    : IQueryHandler<GetMobileCreditQuery, CreditAccountResponse>
{
    public async Task<Result<CreditAccountResponse>> Handle(
        GetMobileCreditQuery request,
        CancellationToken cancellationToken)
    {
        if (request.CustomerId == Guid.Empty
            || !await access.CanAccessAsync(request.CustomerId, request.AccessToken, cancellationToken))
        {
            return Result.Failure<CreditAccountResponse>(CreditErrors.AccountNotFound);
        }

        CreditAccount? account = await accounts.GetByCustomerIdAsync(request.CustomerId, cancellationToken);
        return account is null
            ? new CreditAccountResponse(Guid.Empty, request.CustomerId, 0, 0, 0, 0)
            : CreditMappings.Account(account);
    }
}
