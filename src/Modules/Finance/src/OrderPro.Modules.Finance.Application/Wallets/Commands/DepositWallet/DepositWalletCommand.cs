namespace OrderPro.Modules.Finance.Application.Wallets.Commands.DepositWallet;

public sealed record DepositWalletCommand(
    Guid CustomerId,
    long AmountMinorUnits,
    string Description,
    string IdempotencyKey) : ICommand<WalletOperationResponse>;
