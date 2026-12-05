using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.GetAdminSegmentMemberships;

internal sealed class GetAdminSegmentMembershipsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminSegmentMembershipsQuery, PaginatedResult<AdminSegmentMembershipItemResponse>>
{
    public async Task<Result<PaginatedResult<AdminSegmentMembershipItemResponse>>> Handle(
        GetAdminSegmentMembershipsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string fromSql = "FROM [marketingintel].[SegmentMemberships] AS m";

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", cancellationToken: cancellationToken));

        const string dataSql =
            $"""
            SELECT
                m.Id,
                m.SegmentId,
                m.UserId,
                m.CustomerId,
                m.Reason,
                m.AddedAtUtc,
                m.AddedAtUtc AS ValidFromUtc,
                m.ValidToUtc
            {fromSql}
            ORDER BY m.AddedAtUtc DESC, m.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<AdminSegmentMembershipItemResponse> items = (await connection.QueryAsync<AdminSegmentMembershipItemResponse>(
            new CommandDefinition(
                dataSql,
                new { Offset = (page - 1) * pageSize, PageSize = pageSize },
                cancellationToken: cancellationToken))).AsList();

        return new PaginatedResult<AdminSegmentMembershipItemResponse>(items, page, pageSize, totalCount);
    }
}
