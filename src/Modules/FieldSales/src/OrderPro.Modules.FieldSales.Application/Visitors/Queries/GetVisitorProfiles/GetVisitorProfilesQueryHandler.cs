using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfiles;

internal sealed class GetVisitorProfilesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users,
    IIdentityApi identity,
    IPricingApi pricing)
    : IQueryHandler<GetVisitorProfilesQuery, PaginatedResult<VisitorProfileListItemResponse>>
{
    public async Task<Result<PaginatedResult<VisitorProfileListItemResponse>>> Handle(
        GetVisitorProfilesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedUserIds = [];
        if (search is not null)
        {
            matchedUserIds =
            [
                .. (await identity.SearchUserIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasUserMatch = matchedUserIds.Length > 0;
        IReadOnlyList<Guid> matchingBranchIds = search is null
            ? []
            : await pricing.SearchVendorBranchIdsAsync(search, cancellationToken);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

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
            request.VendorBranchId,
            request.IsActive
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                $"SELECT COUNT(*) {baseSql};",
                parameters,
                cancellationToken: cancellationToken));

        if (totalCount == 0)
        {
            return new PaginatedResult<VisitorProfileListItemResponse>([], page, pageSize, 0);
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

        List<VisitorListRow> rows = (await connection.QueryAsync<VisitorListRow>(
            new CommandDefinition(
                dataSql,
                new
                {
                    parameters.Search,
                    parameters.HasUserMatch,
                    parameters.UserIds,
                    parameters.HasBranchMatches,
                    parameters.BranchIds,
                    request.VendorBranchId,
                    request.IsActive,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken))).AsList();

        if (rows.Count == 0)
        {
            return new PaginatedResult<VisitorProfileListItemResponse>([], page, pageSize, totalCount);
        }

        Guid[] userIds = [.. rows.Select(row => row.UserId).Distinct()];
        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            userIds,
            request.AccessToken,
            cancellationToken);

        var branches =
            (await pricing.LookupVendorBranchesAsync(
                rows.Where(row => row.VendorBranchId.HasValue)
                    .Select(row => row.VendorBranchId!.Value)
                    .Distinct()
                    .ToArray(),
                cancellationToken)).ToDictionary(item => item.Id);

        List<VisitorProfileListItemResponse> items =
        [
            .. rows.Select(row =>
                Map(
                    row,
                    userNames,
                    row.VendorBranchId is Guid branchId && branches.TryGetValue(branchId, out PricingVendorBranchLookup? branch)
                        ? branch
                        : null))
        ];
        return new PaginatedResult<VisitorProfileListItemResponse>(items, page, pageSize, totalCount);
    }

    private static VisitorProfileListItemResponse Map(
        VisitorListRow row,
        IReadOnlyDictionary<Guid, string> userNames,
        PricingVendorBranchLookup? vendorBranch)
    {
        userNames.TryGetValue(row.UserId, out string? userName);

        return new VisitorProfileListItemResponse(
            row.Id,
            new VisitorNamedRef(row.UserId, userName ?? string.Empty),
            row.Code,
            row.SupervisorId is Guid supervisorId
                ? new VisitorNamedRef(supervisorId, row.SupervisorName ?? string.Empty)
                : null,
            row.SalesLineId is Guid salesLineId
                ? new VisitorNamedRef(salesLineId, row.SalesLineName ?? string.Empty)
                : null,
            row.VendorBranchId,
            vendorBranch?.Name,
            vendorBranch?.Code,
            row.OutSourceId,
            row.IsActive,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []));
    }

    private sealed record VisitorListRow(
        Guid Id,
        Guid UserId,
        string Code,
        Guid? SupervisorId,
        string? SupervisorName,
        Guid? SalesLineId,
        string? SalesLineName,
        Guid? VendorBranchId,
        decimal? OutSourceId,
        bool IsActive,
        DateTime CreatedAtUtc,
        byte[] RowVersion);
}
