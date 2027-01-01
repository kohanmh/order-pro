using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.PublicApi;

using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfiles;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.Visitors.Queries;

internal sealed partial class VisitorQueryRepository
{
    public async Task<(int TotalCount, List<VisitorListRow> Rows)> GetVisitorProfilesAsync(int page, int pageSize, string? search, bool hasUserMatch, Guid[] matchedUserIds, IReadOnlyList<Guid> matchingBranchIds, Guid? vendorBranchId, bool? isActive, CancellationToken cancellationToken)
    {

        const string baseSql =
            """
            FROM [fieldsales].VisitorProfiles AS p
            LEFT JOIN [fieldsales].VisitorProfiles AS supervisor ON supervisor.Id = p.SupervisorId
            LEFT JOIN [fieldsales].SalesLines AS line ON line.Id = p.SalesLineId
            WHERE
                (
                    @Search IS NULL
                    OR p.Code LIKE N'%' + @Search + N'%'
                    OR ISNULL(supervisor.Code, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(line.Name, N'') LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), p.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), p.UserId) LIKE N'%' + @Search + N'%'
                    OR (@HasUserMatch = 1 AND p.UserId IN @UserIds)
                    OR (@HasBranchMatches = 1 AND p.VendorBranchId IN @BranchIds)
                )
                AND (@VendorBranchId IS NULL OR p.VendorBranchId = @VendorBranchId)
                AND (@IsActive IS NULL OR p.IsActive = @IsActive)
            """;

        var parameters = new
        {
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
            HasBranchMatches = matchingBranchIds.Count > 0 ? 1 : 0,
            BranchIds = matchingBranchIds.Count > 0 ? matchingBranchIds : [Guid.Empty],
            VendorBranchId = vendorBranchId,
            IsActive = isActive
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "fieldsales.GetVisitorProfiles.ExecuteScalarAsync", $"SELECT COUNT(*) {baseSql};",
                parameters,
                cancellationToken);

        if (totalCount == 0)
        {
            return (0, []);
        }

        string dataSql =
            $"""
            SELECT
                p.Id,
                p.UserId,
                p.Code,
                p.SupervisorId,
                supervisor.Code AS SupervisorName,
                p.SalesLineId,
                line.Name AS SalesLineName,
                p.VendorBranchId,
                p.OutSourceId,
                p.IsActive,
                p.CreatedAtUtc,
                p.RowVersion
            {baseSql}
            ORDER BY p.Code
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await executor.QueryAsync<VisitorListRow>(QueryConsistency.Eventual, "fieldsales.GetVisitorProfiles.QueryAsync", dataSql,
                new
                {
                    parameters.Search,
                    parameters.HasUserMatch,
                    parameters.UserIds,
                    parameters.HasBranchMatches,
                    parameters.BranchIds,
                    parameters.VendorBranchId,
                    parameters.IsActive,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                },
                cancellationToken)).ToList();
        return (totalCount, rows);
    }
}
