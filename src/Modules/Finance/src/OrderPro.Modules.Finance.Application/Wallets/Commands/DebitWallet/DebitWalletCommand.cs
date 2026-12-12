namespace OrderPro.Modules.Finance.Application.Wallets.Commands.DebitWallet;

public sealed record DebitWalletCommand(
    Guid CustomerId,
    Guid OrderId,
    long AmountMinorUnits,
    string IdempotencyKey) : ICommand<WalletOperationResponse>;

