using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListCampaignAssignments;

internal sealed class ListOperationalCampaignAssignmentsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IIdentityUserDirectoryApi identity,
    ICustomerDirectoryApi customers)
    : IQueryHandler<ListOperationalCampaignAssignmentsQuery, IReadOnlyList<OperationalRecord>>
{
    public async Task<Result<IReadOnlyList<OperationalRecord>>> Handle(
        ListOperationalCampaignAssignmentsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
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
        const string sql =
            """
            SELECT TOP (200)
                a.Id,
                a.UserId,
                a.CreatedAtUtc
            FROM [marketingintel].[CampaignAssignments] AS a
            LEFT JOIN [marketingintel].[Campaigns] AS c ON c.Id = a.CampaignId
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), a.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), a.UserId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), a.CampaignId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), a.CustomerId) LIKE N'%' + @Search + N'%'
                    OR LOWER(ISNULL(c.Title, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(ISNULL(a.AssignmentKey, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasUserMatch = 1 AND a.UserId IN @UserIds)
                    OR (@HasCustomerMatch = 1 AND a.CustomerId IN @CustomerIds)
                  )
            ORDER BY a.CreatedAtUtc DESC, a.Id DESC;
            """;

        List<AssignmentRow> rows = (await connection.QueryAsync<AssignmentRow>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    HasUserMatch = hasUserMatch ? 1 : 0,
                    UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
                    HasCustomerMatch = hasCustomerMatch ? 1 : 0,
                    CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty]
                },
                cancellationToken: cancellationToken))).AsList();

        return rows
            .Select(item => new OperationalRecord(item.Id, "campaign-assignments", item.UserId.ToString("D"), item.CreatedAtUtc))
            .ToArray();
    }

    private sealed record AssignmentRow(Guid Id, Guid UserId, DateTime CreatedAtUtc);
}
