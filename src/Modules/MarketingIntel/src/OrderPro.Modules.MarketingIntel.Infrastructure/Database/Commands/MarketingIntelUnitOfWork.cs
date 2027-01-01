using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Database.Commands;

internal sealed class MarketingIntelUnitOfWork(MarketingIntelDbContext context)
    : EfUnitOfWork<MarketingIntelDbContext>(context), IUnitOfWork;
