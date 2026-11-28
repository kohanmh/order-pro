namespace OrderPro.Modules.Finance.Domain.Wallets;

public static class WalletFundingPolicy
{
    public static bool IsValid(bool usesCustomerCredit, bool usesWallet) => !(usesCustomerCredit && usesWallet);
}
