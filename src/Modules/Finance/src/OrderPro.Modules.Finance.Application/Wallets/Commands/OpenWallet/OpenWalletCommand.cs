namespace OrderPro.Modules.Finance.Application.Wallets.Commands.OpenWallet;

public sealed record OpenWalletCommand(
    Guid CustomerId,
    long OpeningBalanceMinorUnits,
    string IdempotencyKey) : ICommand<WalletOperationResponse>;
