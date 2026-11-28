using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Customers;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletReceiptByPath;

internal sealed class GetWalletReceiptByPathQueryHandler(
    IWalletTopUpRepository topUps,
    ICustomerFinancialAccessClient access)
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
        GetWalletReceiptByPathQuery request,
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
