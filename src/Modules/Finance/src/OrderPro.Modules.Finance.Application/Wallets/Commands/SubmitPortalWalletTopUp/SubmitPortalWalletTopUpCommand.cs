namespace OrderPro.Modules.Finance.Application.Wallets.Commands.SubmitPortalWalletTopUp;

public sealed record SubmitPortalWalletTopUpCommand(
    Guid ActorId,
    Guid CustomerId,
    long AmountMinorUnits,
    string ReferenceNumber,
    string? ReceiptObjectKey,
    string Note,
    string IdempotencyKey) : ICommand<WalletTopUpResponse>;
