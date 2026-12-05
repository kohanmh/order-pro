using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.Rfm.Queries.ListRfm;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Rfm.Queries.GetRfm;

internal sealed class GetRfmQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users,
    IHostDirectory host) : IQueryHandler<GetRfmQuery, RfmResponse>
{
    public async Task<Result<RfmResponse>> Handle(GetRfmQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                r.Id,
                r.CustomerId,
                r.UserId,
                r.RecencyDays,
                r.Frequency,
                r.Monetary,
                r.RScore,
                r.FScore,
                r.MScore,
                r.SegmentLabel,
                r.ComputedAtUtc
            FROM [marketingintel].[CustomerRfms] AS r
            WHERE r.Id = @Id;
            """;

        RfmRow? row = await connection.QuerySingleOrDefaultAsync<RfmRow>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<RfmResponse>(MarketingIntelErrors.NotFound);
        }

        IReadOnlyDictionary<Guid, string> customerNames = await ListRfmQueryHandler.LoadCustomerNamesAsync(
            host,
            [row.CustomerId],
            cancellationToken);
        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            row.UserId is Guid userId && userId != Guid.Empty ? [userId] : [],
            cancellationToken);

        return new RfmResponse(
            row.Id,
            ListRfmQueryHandler.Named(row.CustomerId, customerNames),
            ListRfmQueryHandler.NamedOrNull(row.UserId, userNames),
            row.RecencyDays,
            row.Frequency,
            row.Monetary,
            row.RScore,
            row.FScore,
            row.MScore,
            row.SegmentLabel,
            row.ComputedAtUtc);
    }

    private sealed record RfmRow(
        Guid Id,
        Guid CustomerId,
        Guid? UserId,
        int RecencyDays,
        int Frequency,
        decimal Monetary,
        int RScore,
        int FScore,
        int MScore,
        string SegmentLabel,
        DateTime ComputedAtUtc);
}
