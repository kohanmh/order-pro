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

        const string baseSql =
            """
            FROM [engagement].Discounts AS d
            WHERE
                (@Search IS NULL OR @Search = ''
                    OR d.Name LIKE '%' + @Search + '%'
                    OR d.Code LIKE '%' + @Search + '%')
                AND (@Category IS NULL OR d.Category = @Category)
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term, Category = request.Category?.ToString() }, cancellationToken: cancellationToken));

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
            FROM [engagement].Discounts AS d
            WHERE
                (@Search IS NULL OR @Search = ''
                    OR d.Name LIKE '%' + @Search + '%'
                    OR d.Code LIKE '%' + @Search + '%')
                AND (@Category IS NULL OR d.Category = @Category)
            ORDER BY d.CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<GetAdminDiscountsDataRow> rows = (await connection.QueryAsync<GetAdminDiscountsDataRow>(new CommandDefinition(
            dataSql,
            new
            {
                Search = term,
                Category = request.Category?.ToString(),
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            }, cancellationToken: cancellationToken))).AsList();

        var items = rows
            .Select(DiscountAdminMapping.ToResponse)
            .ToList();
        return new PaginatedResult<GetAdminDiscountsResponse>(items, page, pageSize, totalCount);
    }
}

