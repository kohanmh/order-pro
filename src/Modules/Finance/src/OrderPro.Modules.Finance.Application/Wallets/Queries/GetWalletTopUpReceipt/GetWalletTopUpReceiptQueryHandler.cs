using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Domain.Wallets;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUpReceipt;

internal sealed class GetWalletTopUpReceiptQueryHandler(IWalletTopUpRepository topUps)
    : IQueryHandler<GetWalletTopUpReceiptQuery, WalletReceiptResponse>
{
    public async Task<Result<WalletReceiptResponse>> Handle(
        GetWalletTopUpReceiptQuery request,
        CancellationToken cancellationToken)
    {
        WalletTopUpRequest? row = await topUps.GetAsync(request.TopUpId, cancellationToken);
        if (row is null || !request.FinanceAdmin && row.RequestedBy != request.ActorId)
        {
            return Result.Failure<WalletReceiptResponse>(WalletTopUpErrors.ReceiptNotFound);
        }

        WalletReceiptResponse? receipt = WalletMappings.Receipt(row.ReceiptObjectKey);
        return receipt is null
            ? Result.Failure<WalletReceiptResponse>(WalletTopUpErrors.ReceiptNotFound)
            : receipt;
    }
}
