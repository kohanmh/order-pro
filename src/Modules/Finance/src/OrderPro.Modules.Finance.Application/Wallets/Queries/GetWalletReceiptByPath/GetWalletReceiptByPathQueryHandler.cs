using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUps;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletReceiptByPath;

internal sealed class GetWalletReceiptByPathQueryHandler(
    IGetWalletTopUpsReadRepository topUps,
    ICustomerStoreAccessApi customers) : IQueryHandler<GetWalletReceiptByPathQuery, WalletReceiptResponse>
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

        WalletTopUpReceiptRow? row = await topUps.FindReceiptByPathAsync(key, cancellationToken);
        if (row is null)
        {
            return Result.Failure<WalletReceiptResponse>(WalletTopUpErrors.ReceiptNotFound);
        }

        if (!await CanViewAsync(row, request, cancellationToken))
        {
            return Result.Failure<WalletReceiptResponse>(WalletTopUpErrors.ReceiptNotFound);
        }

        WalletReceiptResponse? receipt = WalletMappings.Receipt(row.ReceiptObjectKey);
        return receipt is null
            ? Result.Failure<WalletReceiptResponse>(WalletTopUpErrors.ReceiptNotFound)
            : receipt;
    }

    private async Task<bool> CanViewAsync(
        WalletTopUpReceiptRow row,
        GetWalletReceiptByPathQuery request,
        CancellationToken cancellationToken)
    {
        if (row.RequestedBy == request.ActorId || request.CanReadFinance)
        {
            return true;
        }

        return await customers.CanAccessFinancialScopeAsync(
            request.ActorId,
            row.CustomerId,
            cancellationToken);
    }
}
