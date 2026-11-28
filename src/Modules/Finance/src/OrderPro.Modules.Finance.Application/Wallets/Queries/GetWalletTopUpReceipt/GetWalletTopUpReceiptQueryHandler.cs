using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Customers;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUpReceipt;

internal sealed class GetWalletTopUpReceiptQueryHandler(
    IWalletTopUpRepository topUps,
    ICustomerFinancialAccessClient access)
    : IQueryHandler<GetWalletTopUpReceiptQuery, WalletReceiptResponse>
{
    public async Task<Result<WalletReceiptResponse>> Handle(
        GetWalletTopUpReceiptQuery request,
        CancellationToken cancellationToken)
    {
        WalletTopUpRequest? row = await topUps.GetAsync(request.TopUpId, cancellationToken);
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
        WalletTopUpRequest row,
        GetWalletTopUpReceiptQuery request,
        CancellationToken cancellationToken)
    {
        if (row.RequestedBy == request.ActorId || request.CanReadFinance)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(request.AccessToken))
        {
            return false;
        }

        return await access.CanAccessAsync(row.CustomerId, request.AccessToken, cancellationToken);
    }
}
