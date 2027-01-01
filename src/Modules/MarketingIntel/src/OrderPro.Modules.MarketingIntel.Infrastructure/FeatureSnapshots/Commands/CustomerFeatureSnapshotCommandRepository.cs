using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.FeatureSnapshots;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.FeatureSnapshots.Commands;

internal sealed class CustomerFeatureSnapshotCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<CustomerFeatureSnapshot, Guid, MarketingIntelDbContext>(context), ICustomerFeatureSnapshotCommandRepository;
