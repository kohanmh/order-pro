using OrderPro.Modules.Customers.Domain.StoreCategories;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.Get;

internal sealed class GetStoreCategoryQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStoreCategoryQuery, StoreCategoryDetailResponse>
{
    public async Task<Result<StoreCategoryDetailResponse>> Handle(
        GetStoreCategoryQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT Id, Name, DiscountPercent, IsDefault, SortOrder
            FROM customers.StoreCategories
            WHERE Id = @Id
            """;
        StoreCategoryRow? row = await connection.QuerySingleOrDefaultAsync<StoreCategoryRow>(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<StoreCategoryDetailResponse>(StoreCategoryErrors.NotFound(request.Id));
        }

        const string restrictionSql =
            """
            SELECT Kind, MethodId
            FROM customers.StoreMethodRestrictions
            WHERE Scope = @Scope AND ScopeId = @Id
            """;
        List<RestrictionRow> restrictions = (await connection.QueryAsync<RestrictionRow>(new CommandDefinition(
            restrictionSql,
            new { Scope = "StoreCategory", request.Id }, cancellationToken: cancellationToken))).AsList();

        return new StoreCategoryDetailResponse(
            row.Id,
            row.Name,
            row.DiscountPercent,
            row.IsDefault,
            row.SortOrder,
            restrictions.Where(item => item.Kind == "Payment").Select(item => item.MethodId).ToArray(),
            restrictions.Where(item => item.Kind == "Delivery").Select(item => item.MethodId).ToArray());
    }

    private sealed record StoreCategoryRow(
        Guid Id,
        string Name,
        decimal DiscountPercent,
        bool IsDefault,
        int SortOrder);

    private sealed record RestrictionRow(string Kind, Guid MethodId);
}
