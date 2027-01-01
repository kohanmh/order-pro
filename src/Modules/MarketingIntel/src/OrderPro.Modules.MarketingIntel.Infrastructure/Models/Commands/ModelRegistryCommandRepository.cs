using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.Models;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Models.Commands;

internal sealed class ModelRegistryCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<ModelRegistry, Guid, MarketingIntelDbContext>(context), IModelRegistryCommandRepository
{
    public Task<ModelRegistry?> GetModelByNameVersionAsync(string name, string version, CancellationToken cancellationToken) =>
        FirstRelatedAsync<ModelRegistry>(item => item.Name == name && item.Version == version, cancellationToken);
}
