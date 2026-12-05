using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshots;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshot;

internal sealed class GetFeatureSnapshotQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IHostDirectory host) : IQueryHandler<GetFeatureSnapshotQuery, FeatureSnapshotResponse>
{
    public async Task<Result<FeatureSnapshotResponse>> Handle(
        GetFeatureSnapshotQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                s.Id,
                s.UserId,
                s.CustomerId,
                s.Version,
                s.ValuesJson,
                s.SnapshotAtUtc
            FROM [marketingintel].[FeatureSnapshots] AS s
            WHERE s.Id = @Id;
            """;

        SnapshotRow? row = await connection.QuerySingleOrDefaultAsync<SnapshotRow>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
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

    private sealed record SnapshotRow(
        Guid Id,
        Guid UserId,
        Guid? CustomerId,
        string Version,
        string ValuesJson,
        DateTime SnapshotAtUtc);
}
