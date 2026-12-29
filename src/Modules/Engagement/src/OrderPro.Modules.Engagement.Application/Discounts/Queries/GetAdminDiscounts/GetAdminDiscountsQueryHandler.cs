using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

internal sealed class GetAdminDiscountsQueryHandler(
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminDiscountsQuery, PaginatedResult<GetAdminDiscountsResponse>>
{
    public async Task<Result<PaginatedResult<GetAdminDiscountsResponse>>> Handle(
        GetAdminDiscountsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        // A scheme with no vendor row applies to every vendor, so a vendor filter keeps it.
        const string filterSql =
            """
            FROM [engagement].Discounts AS d
            WHERE
                (@Search IS NULL OR @Search = ''
                    OR d.Name LIKE '%' + @Search + '%'
                    OR d.Code LIKE '%' + @Search + '%')
                AND (@Category IS NULL OR d.Category = @Category)
                AND (@IsActive IS NULL OR d.IsActive = @IsActive)
                AND (@ActiveFromUtc IS NULL OR d.EndsAtUtc IS NULL OR d.EndsAtUtc >= @ActiveFromUtc)
                AND (@ActiveToUtc IS NULL OR d.StartsAtUtc IS NULL OR d.StartsAtUtc <= @ActiveToUtc)
                AND (@VendorId IS NULL
                    OR NOT EXISTS (
                        SELECT 1
                        FROM [engagement].DiscountVendors AS v
                        WHERE v.DiscountId = d.Id)
                    OR EXISTS (
                        SELECT 1
                        FROM [engagement].DiscountVendors AS v
                        WHERE v.DiscountId = d.Id AND v.VendorId = @VendorId))
            """;

        var filter = new
        {
            Search = term,
            Category = request.Category?.ToString(),
            request.IsActive,
            request.ActiveFromUtc,
            request.ActiveToUtc,
            request.VendorId
        };

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {filterSql};",
            filter,
            cancellationToken: cancellationToken));

        const string dataSql =
            """
            SELECT 
                d.Id,
                d.Name,
                d.Code,
                d.Category,
                d.ValueKind,
                d.Value,
                d.IsActive,
                d.IsExclusive,
                d.StartsAtUtc,
                d.EndsAtUtc,
                d.RowVersion
            """;

        List<GetAdminDiscountsDataRow> rows = (await connection.QueryAsync<GetAdminDiscountsDataRow>(new CommandDefinition(
            $"""
            {dataSql}
            {filterSql}
            ORDER BY d.CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """,
            new
            {
                filter.Search,
                filter.Category,
                filter.IsActive,
                filter.ActiveFromUtc,
                filter.ActiveToUtc,
                filter.VendorId,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            },
            cancellationToken: cancellationToken))).AsList();

        var items = rows
            .Select(DiscountAdminMapping.ToResponse)
            .ToList();
        return new PaginatedResult<GetAdminDiscountsResponse>(items, page, pageSize, totalCount);
    }
}

