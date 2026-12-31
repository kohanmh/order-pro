namespace OrderPro.Modules.Finance.PublicApi;

public sealed record FinanceWalletSnapshot(
    Guid WalletId,
    Guid CustomerId,
    long BalanceMinorUnits,
    bool IsActive);
