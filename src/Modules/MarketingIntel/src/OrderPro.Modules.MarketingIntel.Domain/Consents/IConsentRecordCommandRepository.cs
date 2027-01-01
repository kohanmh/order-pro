using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Consents;

public interface IConsentRecordCommandRepository : IGenericCommandRepository<ConsentRecord, Guid>
{
    Task<ConsentRecord?> LatestConsentAsync(
        Guid? userId,
        string destination,
        IntelChannel channel,
        ConsentPurpose purpose,
        CancellationToken cancellationToken);
}
