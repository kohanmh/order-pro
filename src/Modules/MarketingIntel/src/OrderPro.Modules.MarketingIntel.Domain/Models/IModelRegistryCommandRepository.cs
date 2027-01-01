using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Models;

public interface IModelRegistryCommandRepository : IGenericCommandRepository<ModelRegistry, Guid>
{
    Task<ModelRegistry?> GetModelByNameVersionAsync(string name, string version, CancellationToken cancellationToken);
}
