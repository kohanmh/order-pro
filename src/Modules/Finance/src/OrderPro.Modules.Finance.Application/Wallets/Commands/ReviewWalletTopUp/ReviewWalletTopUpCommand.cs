namespace OrderPro.Modules.Finance.Application.Wallets.Commands.ReviewWalletTopUp;

public sealed record ReviewWalletTopUpCommand(
    Guid ActorId,
    Guid TopUpId,
    bool Approve,
    string ReviewNote,
    string RowVersion,
    string IdempotencyKey) : ICommand<WalletTopUpResponse>;
