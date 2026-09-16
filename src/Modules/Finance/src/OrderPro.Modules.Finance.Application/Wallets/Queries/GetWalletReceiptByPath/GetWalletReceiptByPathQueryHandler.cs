using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Domain.Wallets;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletReceiptByPath;

internal sealed class GetWalletReceiptByPathQueryHandler(IWalletTopUpRepository topUps)
    : IQueryHandler<GetWalletReceiptByPathQuery, WalletReceiptResponse>
{
    public async Task<Result<WalletReceiptResponse>> Handle(
        GetWalletReceiptByPathQuery request,
        CancellationToken cancellationToken)
    {
        string? key = WalletReceiptPathPolicy.Normalize(request.ReceiptPath);
        if (key is null)
        {
            return Result.Failure<WalletReceiptResponse>(WalletTopUpErrors.ReceiptNotFound);
        }

        WalletTopUpRequest? row = await topUps.GetByReceiptKeyAsync(key, cancellationToken);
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
