using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendors;

internal sealed class GetVendorsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetVendorsQuery, PaginatedResult<VendorSummaryResponse>>
{
    public async Task<Result<PaginatedResult<VendorSummaryResponse>>> Handle(
        GetVendorsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [pricing].Vendors AS v
            WHERE v.IsActive = 1
              AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR v.Name LIKE '%' + @Search + '%'
                    OR v.Code LIKE '%' + @Search + '%')
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(countSql, new { Search = term });

        string dataSql =
            $"""
            SELECT v.Id, v.Name, v.ImagePath
            {baseSql}
            ORDER BY v.Name ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<VendorSummaryResponse> items = (await connection.QueryAsync<VendorSummaryResponse>(
            dataSql,
            new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize })).AsList();

        return new PaginatedResult<VendorSummaryResponse>(
            items.Select(x => x with { ImagePath = ToPublicImagePath(x.ImagePath) }).ToList(),
            page,
            pageSize,
            totalCount);
    }

    private string? ToPublicImagePath(string? value) =>
        string.IsNullOrEmpty(value) ? null : storage.ToPublicPath(value);
}
