using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.FeatureSnapshots;

public interface ICustomerFeatureSnapshotCommandRepository : IGenericCommandRepository<CustomerFeatureSnapshot, Guid>;
