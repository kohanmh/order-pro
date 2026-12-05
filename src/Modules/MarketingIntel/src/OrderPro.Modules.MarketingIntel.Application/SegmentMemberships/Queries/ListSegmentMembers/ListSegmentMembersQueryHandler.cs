using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.ListSegmentMembers;

internal sealed class ListSegmentMembersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<ListSegmentMembersQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        ListSegmentMembersQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string existsSql =
            """
            SELECT TOP (1) s.Id
            FROM [marketingintel].[Segments] AS s
            WHERE s.Id = @SegmentId;
            """;

        Guid? segmentId = await connection.QuerySingleOrDefaultAsync<Guid?>(
            new CommandDefinition(
                existsSql,
                new { request.SegmentId },
                cancellationToken: cancellationToken));
        if (segmentId is null)
        {
            return Result.Failure<IReadOnlyList<Guid>>(MarketingIntelErrors.NotFound);
        }

        const string sql =
            """
            SELECT m.UserId
            FROM [marketingintel].[SegmentMemberships] AS m
            WHERE m.SegmentId = @SegmentId
            ORDER BY m.AddedAtUtc DESC, m.Id DESC;
            """;

        List<Guid> userIds = (await connection.QueryAsync<Guid>(
            new CommandDefinition(
                sql,
                new { request.SegmentId },
                cancellationToken: cancellationToken))).AsList();

        return userIds;
    }
}
