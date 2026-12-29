using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.FieldSales.Application.SalesLines;

internal sealed class GetSalesLinesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingApi pricing)
    : IQueryHandler<GetSalesLinesQuery, PaginatedResult<SalesLineResponse>>
{
    public async Task<Result<PaginatedResult<SalesLineResponse>>> Handle(
        GetSalesLinesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        IReadOnlyList<Guid> matchingBranchIds = search is null
            ? []
            : await pricing.SearchVendorBranchIdsAsync(search, cancellationToken);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [fieldsales].SalesLines AS l
            WHERE
                (
                    @Search IS NULL
                    OR LOWER(l.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(l.Code) LIKE N'%' + LOWER(@Search) + N'%'
                    OR CONVERT(nvarchar(36), l.Id) LIKE N'%' + @Search + N'%'
                    OR (@HasBranchMatches = 1 AND l.VendorBranchId IN @MatchingBranchIds)
                )
                AND (@VendorBranchId IS NULL OR l.VendorBranchId = @VendorBranchId)
                AND (@IsActive IS NULL OR l.IsActive = @IsActive)
            """;
        var filter = new
        {
            Search = search,
            HasBranchMatches = matchingBranchIds.Count > 0 ? 1 : 0,
            MatchingBranchIds = matchingBranchIds,
            request.VendorBranchId,
            request.IsActive
        };
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            filter,
            cancellationToken: cancellationToken));
        if (totalCount == 0)
        {
            return new PaginatedResult<SalesLineResponse>([], page, pageSize, 0);
        }

        string sql =
            $"""
            SELECT
                l.Id,
                l.Name,
                l.Code,
                l.VendorBranchId,
                l.OutSourceId,
                l.IsActive,
                l.CreatedAtUtc,
                l.UpdatedAtUtc,
                l.RowVersion
            {baseSql}
            ORDER BY l.Code, l.Id
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<SalesLineMapper.SalesLineRow> rows =
            (await connection.QueryAsync<SalesLineMapper.SalesLineRow>(new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    HasBranchMatches = matchingBranchIds.Count > 0 ? 1 : 0,
                    MatchingBranchIds = matchingBranchIds,
                    request.VendorBranchId,
                    request.IsActive,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken))).AsList();
        var branches =
            (await pricing.LookupVendorBranchesAsync(
                rows.Where(row => row.VendorBranchId.HasValue)
                    .Select(row => row.VendorBranchId!.Value)
                    .Distinct()
                    .ToArray(),
                cancellationToken)).ToDictionary(item => item.Id);
        return new PaginatedResult<SalesLineResponse>(
            rows.Select(row =>
                SalesLineMapper.Map(
                    row,
                    row.VendorBranchId is Guid branchId && branches.TryGetValue(branchId, out PricingVendorBranchLookup? branch)
                        ? branch
                        : null)).ToList(),
            page,
            pageSize,
            totalCount);
    }
}
