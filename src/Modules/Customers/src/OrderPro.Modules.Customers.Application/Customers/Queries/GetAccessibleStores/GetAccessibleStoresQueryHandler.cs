using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores;

internal sealed class GetAccessibleStoresQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAccessibleStoresQuery, IReadOnlyList<AccessibleStoreResponse>>
{
    public async Task<Result<IReadOnlyList<AccessibleStoreResponse>>> Handle(
        GetAccessibleStoresQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
            SELECT
                s.[Id] AS {nameof(AccessibleStoreResponse.Id)},
                s.[Name] AS {nameof(AccessibleStoreResponse.Name)},
                s.[Code] AS {nameof(AccessibleStoreResponse.Code)}
            FROM [customers].Stores AS s
            WHERE s.[CustomerId] = @CustomerId
              AND s.[IsActive] = 1
              AND (@DelegatedStoreId IS NULL OR s.[Id] = @DelegatedStoreId)
              AND (
                    NOT EXISTS (
                        SELECT 1 FROM [customers].StoreAccessGrants AS g
                        WHERE g.[UserId] = @UserId AND g.[CustomerId] = @CustomerId)
                    OR EXISTS (
                        SELECT 1 FROM [customers].StoreAccessGrants AS g
                        WHERE g.[UserId] = @UserId AND g.[StoreId] = s.[Id]))
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), s.[Id]) LIKE N'%' + @Search + N'%'
                    OR LOWER(s.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(s.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY s.[Name];
            """;
        var parameters = new
        {
            request.UserId,
            request.CustomerId,
            request.DelegatedStoreId,
            Search = search
        };
        List<AccessibleStoreResponse> items =
            (await connection.QueryAsync<AccessibleStoreResponse>(new CommandDefinition(sql, parameters, cancellationToken: cancellationToken))).AsList();

        return items;
    }
}
