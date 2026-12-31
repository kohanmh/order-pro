using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.GetAdminSegmentMemberships;

internal sealed class GetAdminSegmentMembershipsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IIdentityUserDirectoryApi identity,
    ICustomerDirectoryApi customers)
    : IQueryHandler<GetAdminSegmentMembershipsQuery, PaginatedResult<AdminSegmentMembershipItemResponse>>
{
    public async Task<Result<PaginatedResult<AdminSegmentMembershipItemResponse>>> Handle(
        GetAdminSegmentMembershipsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedUserIds = [];
        Guid[] matchedCustomerIds = [];
        if (search is not null)
        {
            matchedUserIds =
            [
                .. (await identity.SearchUserIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
            matchedCustomerIds =
            [
                .. (await customers.SearchCustomerIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasUserMatch = matchedUserIds.Length > 0;
        bool hasCustomerMatch = matchedCustomerIds.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string fromSql =
            """
            FROM [marketingintel].[SegmentMemberships] AS m
            LEFT JOIN [marketingintel].[Segments] AS s ON s.Id = m.SegmentId
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), m.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), m.SegmentId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), m.UserId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), m.CustomerId) LIKE N'%' + @Search + N'%'
                    OR LOWER(m.Reason) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(ISNULL(s.Name, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasUserMatch = 1 AND m.UserId IN @UserIds)
                    OR (@HasCustomerMatch = 1 AND m.CustomerId IN @CustomerIds)
                  )
            """;
        var parameters = new
        {
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", parameters, cancellationToken: cancellationToken));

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
                parameters,
                cancellationToken: cancellationToken))).AsList();

        return new PaginatedResult<AdminSegmentMembershipItemResponse>(items, page, pageSize, totalCount);
    }
}
