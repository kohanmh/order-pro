using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Audit;

public interface IIntelAuditLogCommandRepository : IGenericCommandRepository<IntelAuditLog, Guid>;
