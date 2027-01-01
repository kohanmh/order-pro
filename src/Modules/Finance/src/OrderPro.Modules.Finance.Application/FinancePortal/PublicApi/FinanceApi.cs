using OrderPro.BuildingBlocks.Application.Composition;
using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Credits;
using OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccount;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletPortal;
using OrderPro.Modules.Finance.PublicApi;

namespace OrderPro.Modules.Finance.Application.FinancePortal.PublicApi;

[ModulePublicApi(typeof(IFinanceApi))]
internal sealed class FinanceApi(ISender sender, ILogger<FinanceApi> logger) : IFinanceApi
{
    public async Task<Result<FinanceWalletSnapshot>> GetWalletAsync(
        Guid customerId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty || userId == Guid.Empty)
        {
            return Result.Failure<FinanceWalletSnapshot>(
                Error.Problem("Finance.InvalidScope", "Customer and user are required."));
        }

        Result<WalletPortalResponse> result = await sender.Send(
            new GetWalletPortalQuery(customerId, userId, CustomerAdmin: false),
            cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(
                    "FinanceApi GetWalletAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return Result.Failure<FinanceWalletSnapshot>(result.Error);
        }

        WalletPortalResponse wallet = result.Value;
        return Result.Success(new FinanceWalletSnapshot(
            wallet.WalletId,
            wallet.CustomerId,
            wallet.BalanceMinorUnits,
            wallet.IsActive));
    }

    public async Task<Result<FinanceCreditSnapshot>> GetCreditAccountAsync(
        Guid customerId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty || userId == Guid.Empty)
        {
            return Result.Failure<FinanceCreditSnapshot>(
                Error.Problem("Finance.InvalidScope", "Customer and user are required."));
        }

        Result<CreditAccountResponse> result = await sender.Send(
            new GetCreditAccountQuery(customerId, userId),
            cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(
                    "FinanceApi GetCreditAccountAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return Result.Failure<FinanceCreditSnapshot>(result.Error);
        }

        CreditAccountResponse credit = result.Value;
        return Result.Success(new FinanceCreditSnapshot(
            credit.Id,
            credit.CustomerId,
            credit.LimitMinorUnits,
            credit.CommittedMinorUnits,
            credit.ReservedMinorUnits,
            credit.AvailableMinorUnits));
    }
}
