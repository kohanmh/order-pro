using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.Infrastructure.Finance;

internal sealed class WalletTransactionRepository(CommandRepositoryContext<FinanceDbContext> session)
    : GenericCommandRepository<WalletTransaction, Guid, FinanceDbContext>(session), IWalletTransactionCommandRepository
{
}
