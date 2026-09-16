using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletById;

public sealed record GetWalletByIdQuery(Guid Id) : IQuery<WalletResponse>;
