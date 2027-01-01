using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;
using OrderPro.Modules.MarketingIntel.Application.Rfm.Queries.GetRfm;
using OrderPro.Modules.MarketingIntel.Application.Rfm.Queries.ListRfm;
using OrderPro.Modules.MarketingIntel.Application.Rfm.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Application.Rfm.Queries;

public interface IRfmQueryRepository : IQueryRepository
{
    Task<GetRfmRow?> GetRfmAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ListRfmRow>> ListRfmAsync(string? search, bool hasCustomerMatch, Guid[] matchedCustomerIds, CancellationToken cancellationToken);
}
