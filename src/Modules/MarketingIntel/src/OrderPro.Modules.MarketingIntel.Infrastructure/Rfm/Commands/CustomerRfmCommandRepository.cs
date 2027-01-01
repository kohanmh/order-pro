using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.Rfm;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Rfm.Commands;

internal sealed class CustomerRfmCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<CustomerRfm, Guid, MarketingIntelDbContext>(context), ICustomerRfmCommandRepository
{
    public async Task ReplaceAsync(IReadOnlyList<CustomerRfm> rows, CancellationToken cancellationToken)
    {
        List<CustomerRfm> existing = await LoadAsync(_ => true, cancellationToken);
        RemoveRelatedRange(existing);
        foreach (CustomerRfm row in rows)
        {
            Add(row);
        }
    }

    public async Task<IReadOnlyList<CustomerRfm>> ListRfmAsync(CancellationToken cancellationToken) =>
        await LoadOrderedAsync(item => item.CustomerId, cancellationToken);
}
