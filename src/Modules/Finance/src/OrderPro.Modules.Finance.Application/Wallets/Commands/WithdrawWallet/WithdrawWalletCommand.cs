namespace OrderPro.Modules.Finance.Application.Wallets.Commands.WithdrawWallet;

public sealed record WithdrawWalletCommand(
    Guid CustomerId,
    long AmountMinorUnits,
    string Description,
    string IdempotencyKey) : ICommand<WalletOperationResponse>;
