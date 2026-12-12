namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletPortal;

public sealed record GetWalletPortalQuery(
    Guid CustomerId,
    Guid ActorId,
    bool CustomerAdmin) : IQuery<WalletPortalResponse>;
