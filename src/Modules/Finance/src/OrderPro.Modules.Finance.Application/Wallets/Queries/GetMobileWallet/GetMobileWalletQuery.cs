namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetMobileWallet;

public static class MobileWalletMapping
{
    public static MobileWalletResponse From(WalletPortalResponse value) =>
        new(
            value.BalanceMinorUnits,
            value.IsActive,
            value.Transactions
                .Select(item => new MobileWalletTransactionResponse(
                    item.Id,
                    item.Type,
                    item.AmountMinorUnits,
                    item.BalanceAfterMinorUnits,
                    item.Description,
                    item.CreatedAtUtc))
                .ToArray(),
            value.TopUps
                .Select(item => new MobileWalletTopUpResponse(
                    item.Id,
                    item.AmountMinorUnits,
                    item.ReferenceNumber,
                    item.Status,
                    item.ReceiptObjectKey))
                .ToArray());
}
