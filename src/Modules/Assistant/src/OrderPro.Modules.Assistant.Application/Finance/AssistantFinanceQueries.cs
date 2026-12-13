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

        return JsonSerializer.Serialize(new
        {
            success = wallet.IsSuccess || credit.IsSuccess,
            source = FinanceReadReply.WalletSource + "+" + FinanceReadReply.CreditSource,
            wallet = wallet.IsSuccess
                ? (object)new
                {
                    walletId = wallet.Value.WalletId,
                    customerId = wallet.Value.CustomerId,
                    balanceMinorUnits = wallet.Value.BalanceMinorUnits,
                    isActive = wallet.Value.IsActive
                }
                : new { detail = wallet.Error.Code },
            credit = credit.IsSuccess
                ? (object)new
                {
                    id = credit.Value.Id,
                    customerId = credit.Value.CustomerId,
                    limitMinorUnits = credit.Value.LimitMinorUnits,
                    committedMinorUnits = credit.Value.CommittedMinorUnits,
                    reservedMinorUnits = credit.Value.ReservedMinorUnits,
                    availableMinorUnits = credit.Value.AvailableMinorUnits
                }
                : new { detail = credit.Error.Code }
        });
    }
}
