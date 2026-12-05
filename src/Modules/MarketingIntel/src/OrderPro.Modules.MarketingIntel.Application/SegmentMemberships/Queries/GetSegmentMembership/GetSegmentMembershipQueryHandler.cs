using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.GetSegmentMembership;

internal sealed class GetSegmentMembershipQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetSegmentMembershipQuery, SegmentMembershipResponse>
{
    public async Task<Result<SegmentMembershipResponse>> Handle(
        GetSegmentMembershipQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                m.Id,
                m.SegmentId,
                m.UserId,
                m.CustomerId,
                m.Reason,
                m.AddedAtUtc,
                m.AddedAtUtc AS ValidFromUtc,
                m.ValidToUtc
            FROM [marketingintel].[SegmentMemberships] AS m
            WHERE m.Id = @Id;
            """;

        SegmentMembershipResponse? row = await connection.QuerySingleOrDefaultAsync<SegmentMembershipResponse>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));

        return row is null
            ? Result.Failure<SegmentMembershipResponse>(MarketingIntelErrors.NotFound)
            : row;
    }
}
