namespace OrderPro.Modules.Finance.Domain.WalletTransactions;

public static class WalletTransactionFilterPolicy
{
    public static WalletOperationType? Parse(string? value) =>
        Enum.TryParse(value, true, out WalletOperationType parsed) ? parsed : null;
}
