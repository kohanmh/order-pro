using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Blacklist;

public interface IBlacklistEntryCommandRepository : IGenericCommandRepository<BlacklistEntry, Guid>
{
    Task<bool> IsBlacklistedAsync(Guid? userId, string destination, CancellationToken cancellationToken);
}
