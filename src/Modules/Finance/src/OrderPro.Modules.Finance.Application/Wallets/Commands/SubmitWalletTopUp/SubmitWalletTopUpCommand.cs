namespace OrderPro.Modules.Finance.Application.Wallets.Commands.SubmitWalletTopUp;

public sealed record SubmitWalletTopUpCommand(
    Guid ActorId,
    Guid CustomerId,
    long AmountMinorUnits,
    string ReferenceNumber,
    string? ReceiptObjectKey,
    string Note,
    string IdempotencyKey) : ICommand<WalletTopUpResponse>;
