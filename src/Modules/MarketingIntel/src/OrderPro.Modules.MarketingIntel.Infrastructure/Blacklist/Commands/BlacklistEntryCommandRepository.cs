using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.Blacklist;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Blacklist.Commands;

internal sealed class BlacklistEntryCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<BlacklistEntry, Guid, MarketingIntelDbContext>(context), IBlacklistEntryCommandRepository
{
    public Task<bool> IsBlacklistedAsync(Guid? userId, string destination, CancellationToken cancellationToken)
    {
        string normalized = destination.Trim();
        return ExistsAsync(
            item => item.IsActive && (userId != null && item.UserId == userId || normalized.Length > 0 && item.Destination == normalized),
            cancellationToken);
    }
}
