using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAdminPromotions;

internal sealed class GetAdminPromotionsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminPromotionsQuery, PaginatedResult<PromotionAdminResponse>>
{
    public async Task<Result<PaginatedResult<PromotionAdminResponse>>> Handle(
        GetAdminPromotionsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        const string baseSql =
            """
            FROM [engagement].Promotions AS p
            WHERE @Search IS NULL OR @Search = '' OR p.Code LIKE '%' + @Search + '%'
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT p.Id, p.Code, p.ValueKind, p.Value, p.MinimumAmount, p.UsageLimit, p.ReservedUses,
                   p.CommittedUses, p.Budget, p.ReservedBudget, p.CommittedBudget, p.StartsAtUtc,
                   p.EndsAtUtc, p.IsActive, p.RowVersion
            {baseSql}
            ORDER BY p.StartsAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<PromotionAdminRow> rows = (await connection.QueryAsync<PromotionAdminRow>(new CommandDefinition(
            dataSql,
            new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken: cancellationToken))).AsList();
        var items = rows.Select(PromotionAdminMapping.ToResponse).ToList();
        return new PaginatedResult<PromotionAdminResponse>(items, page, pageSize, totalCount);
    }
}

internal sealed record PromotionAdminRow(
    Guid Id,
    string Code,
    string ValueKind,
    decimal Value,
    decimal MinimumAmount,
    int UsageLimit,
    int ReservedUses,
    int CommittedUses,
    decimal Budget,
    decimal ReservedBudget,
    decimal CommittedBudget,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    bool IsActive,
    byte[] RowVersion);

internal static class PromotionAdminMapping
{
    public static PromotionAdminResponse ToResponse(PromotionAdminRow row) =>
        new(
            row.Id,
            row.Code,
            row.ValueKind,
            row.Value,
            row.MinimumAmount,
            row.UsageLimit,
            row.ReservedUses,
            row.CommittedUses,
            row.Budget,
            row.ReservedBudget,
            row.CommittedBudget,
            row.StartsAtUtc,
            row.EndsAtUtc,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion ?? []));
}
