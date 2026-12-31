using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUps;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUpReceipt;

internal sealed class GetWalletTopUpReceiptQueryHandler(
    IGetWalletTopUpsReadRepository topUps,
    ICustomerStoreAccessApi customers) : IQueryHandler<GetWalletTopUpReceiptQuery, WalletReceiptResponse>
{
    public async Task<Result<WalletReceiptResponse>> Handle(GetWalletTopUpReceiptQuery request, CancellationToken cancellationToken)
    {
        WalletTopUpReceiptRow? row = await topUps.FindReceiptAsync(request.TopUpId, cancellationToken);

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
        GetWalletTopUpReceiptQuery request,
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
