using OrderPro.Modules.Customers.Domain.CustomerCategories;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.Get;

internal sealed class GetCustomerCategoryQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCustomerCategoryQuery, CustomerCategoryDetailResponse>
{
    public async Task<Result<CustomerCategoryDetailResponse>> Handle(
        GetCustomerCategoryQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                Id,
                Name,
                Slug,
                Description,
                Color,
                SortOrder,
                IsActive,
                RowVersion
            FROM customers.CustomerCategories
            WHERE Id = @Id
            """;
        CategoryRow? row = await connection.QuerySingleOrDefaultAsync<CategoryRow>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<CustomerCategoryDetailResponse>(CustomerCategoryErrors.NotFound(request.Id));
        }

        return new CustomerCategoryDetailResponse(row.Id,row.Name,row.Slug,row.Description,row.Color,row.SortOrder,row.IsActive,Convert.ToBase64String(row.RowVersion));
    }

    private sealed record CategoryRow(
        Guid Id,
        string Name,
        string Slug,
        string Description,
        string Color,
        int SortOrder,
        bool IsActive,
        byte[] RowVersion);
}
