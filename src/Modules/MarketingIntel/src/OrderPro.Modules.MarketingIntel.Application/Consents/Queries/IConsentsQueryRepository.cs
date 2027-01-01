using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Application.Consents.Queries.GetConsent;
using OrderPro.Modules.MarketingIntel.Application.Consents.Queries.ListConsents;
using OrderPro.Modules.MarketingIntel.Application.Consents.ReadModels;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Queries;

public interface IConsentsQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<ListMobileConsentsRow>> ListMobileConsentsAsync(Guid userId, CancellationToken cancellationToken);

    Task<GetConsentRow?> GetConsentAsync(Guid id, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<ListConsentsRow> Rows)> ListConsentsAsync(string? search, int page, int pageSize, bool hasUserMatch, Guid[] matchedUserIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<ListConsentsRow>> ListConsentsForUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<string?> GetLatestDecisionAsync(Guid? userId, string destination, IntelChannel channel, ConsentPurpose purpose, CancellationToken cancellationToken);
}
