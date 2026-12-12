namespace OrderPro.Modules.Finance.Application.Wallets.Commands.RefundWallet;

public sealed record RefundWalletCommand(
    Guid CustomerId,
    Guid OrderId,
    long AmountMinorUnits,
    string IdempotencyKey) : ICommand<WalletOperationResponse>;
