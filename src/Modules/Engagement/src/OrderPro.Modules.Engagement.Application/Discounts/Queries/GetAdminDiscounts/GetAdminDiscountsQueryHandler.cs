using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

internal sealed class GetAdminDiscountsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminDiscountsQuery, PaginatedResult<DiscountAdminResponse>>
{
    public async Task<Result<PaginatedResult<DiscountAdminResponse>>> Handle(
        GetAdminDiscountsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PricingPaging.Normalize(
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        int totalCount = await connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term, Category = request.Category?.ToString() });

        const string dataSql =
            """
            SELECT d.Id, d.Name, d.Code, d.RequiresCode, d.Category, d.ValueKind, d.Value,
                   d.MinimumCartAmount, d.MaximumDiscountAmount, d.PaymentMethodId, d.QuantityUnit,
                   d.MinimumQuantity, d.IsExclusive, d.IsActive, d.StartsAtUtc, d.EndsAtUtc, d.Priority,
                   d.UsageLimit, d.UsageCount, d.ReservedUsageCount, d.MaximumDiscountedQuantity,
                   d.DiscountedQuantity, d.ReservedDiscountedQuantity, d.TargetingJson, d.CreatedAtUtc, d.RowVersion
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

        List<DiscountDataRow> rows = (await connection.QueryAsync<DiscountDataRow>(
            dataSql,
            new
            {
                Search = term,
                Category = request.Category?.ToString(),
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            })).AsList();

        IReadOnlyList<DiscountAdminResponse> items = await MapAsync(connection, rows);
        return new PaginatedResult<DiscountAdminResponse>(items.ToList(), page, pageSize, totalCount);
    }

    internal static async Task<IReadOnlyList<DiscountAdminResponse>> MapAsync(
        DbConnection connection,
        IReadOnlyList<DiscountDataRow> rows)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Guid[] ids = rows.Select(x => x.Id).ToArray();
        const string tierSql =
            """
            SELECT t.Id, t.DiscountId, t.MinQuantity, t.MaxQuantity, t.MinAmount, t.MaxAmount, t.Value
            FROM [engagement].DiscountTiers AS t
            WHERE t.DiscountId IN @Ids
            ORDER BY t.MinQuantity, t.MinAmount, t.Id;
            """;
        List<DiscountTierDataRow> tiers =
            (await connection.QueryAsync<DiscountTierDataRow>(tierSql, new { Ids = ids })).AsList();
        ILookup<Guid, DiscountTierDataRow> byDiscount = tiers.ToLookup(x => x.DiscountId);
        return rows.Select(row => DiscountAdminMapping.ToResponse(row, byDiscount[row.Id].ToArray())).ToArray();
    }
}
