using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Finance.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Finance;

internal static class AssistantFinanceQueries
{
    internal static async Task<Result<string>> GetWalletAndCreditAsync(
        IFinanceApi finance,
        Guid customerId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        Task<Result<FinanceWalletSnapshot>> walletTask =
            finance.GetWalletAsync(customerId, userId, cancellationToken);
        Task<Result<FinanceCreditSnapshot>> creditTask =
            finance.GetCreditAccountAsync(customerId, userId, cancellationToken);
        await Task.WhenAll(walletTask, creditTask);

        Result<FinanceWalletSnapshot> wallet = await walletTask;
        Result<FinanceCreditSnapshot> credit = await creditTask;

        bool walletOk = wallet.IsSuccess;
        bool creditOk = credit.IsSuccess;
        string status = "unavailable";
        if (walletOk && creditOk)
        {
            status = "ok";
        }
        else if (walletOk || creditOk)
        {
            status = "partial";
        }
        return JsonSerializer.Serialize(new
        {
            success = walletOk || creditOk,
            status,
            source = "finance.wallet+finance.credit-account",
            observedAtUtc = DateTime.UtcNow,
            currencyConfirmed = false,
            wallet = walletOk
                ? (object)new
                {
                    status = "ok",
                    walletId = wallet.Value.WalletId,
                    balanceMinorUnits = wallet.Value.BalanceMinorUnits,
                    isActive = wallet.Value.IsActive
                }
                : new { status = "unavailable", reason = wallet.Error.Code },
            credit = creditOk
                ? (object)new
                {
                    status = "ok",
                    id = credit.Value.Id,
                    limitMinorUnits = credit.Value.LimitMinorUnits,
                    committedMinorUnits = credit.Value.CommittedMinorUnits,
                    reservedMinorUnits = credit.Value.ReservedMinorUnits,
                    availableMinorUnits = credit.Value.AvailableMinorUnits
                }
                : new { status = "unavailable", reason = credit.Error.Code }
        });
    }
}
