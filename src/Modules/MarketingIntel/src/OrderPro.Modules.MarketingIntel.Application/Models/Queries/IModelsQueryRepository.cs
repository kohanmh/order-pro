using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.Models.Queries.GetModel;
using OrderPro.Modules.MarketingIntel.Application.Models.Queries.GetModels;
using OrderPro.Modules.MarketingIntel.Application.Models.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Queries;

public interface IModelsQueryRepository : IQueryRepository
{
    Task<GetModelRow?> GetModelAsync(Guid id, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<GetModelsRow> Rows)> GetModelsAsync(string? search, int page, int pageSize, CancellationToken cancellationToken);
}
