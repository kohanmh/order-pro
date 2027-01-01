using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries;
using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshots;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshot;

internal sealed class GetFeatureSnapshotQueryHandler(
    IFeatureSnapshotsQueryRepository queries,
    IHostDirectory host) : IQueryHandler<GetFeatureSnapshotQuery, FeatureSnapshotResponse>
{
    public async Task<Result<FeatureSnapshotResponse>> Handle(
        GetFeatureSnapshotQuery request,
        CancellationToken cancellationToken)
    {
        GetFeatureSnapshotRow? row = await queries.GetFeatureSnapshotAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<FeatureSnapshotResponse>(MarketingIntelErrors.NotFound);
        }

        IReadOnlyDictionary<Guid, string> customerNames = await GetFeatureSnapshotsQueryHandler.LoadCustomerNamesAsync(
            host,
            row.CustomerId is Guid customerId && customerId != Guid.Empty ? [customerId] : [],
            cancellationToken);

        return new FeatureSnapshotResponse(
            row.Id,
            row.UserId,
            GetFeatureSnapshotsQueryHandler.NamedOrNull(row.CustomerId, customerNames),
            row.Version,
            row.ValuesJson,
            row.SnapshotAtUtc);
    }
}
