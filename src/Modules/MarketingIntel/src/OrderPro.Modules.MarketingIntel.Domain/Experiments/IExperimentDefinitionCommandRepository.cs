using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Experiments;

public interface IExperimentDefinitionCommandRepository : IGenericCommandRepository<ExperimentDefinition, Guid>;
