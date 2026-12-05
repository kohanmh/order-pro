using OrderPro.Modules.Customers.Domain.Stores;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetIntelligenceStores;

internal sealed class GetIntelligenceStoresQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetIntelligenceStoresQuery, IReadOnlyList<IntelligenceStoreResponse>>
{
    public async Task<Result<IReadOnlyList<IntelligenceStoreResponse>>> Handle(
        GetIntelligenceStoresQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT TOP (2000)
                s.Id,
                s.CustomerId,
                s.Code,
                s.Name,
                s.CityId,
                s.IsActive
            FROM [customers].Stores AS s
            WHERE @CustomerId IS NULL OR s.CustomerId = @CustomerId
            ORDER BY s.Name;
            """;

        List<IntelligenceStoreResponse> items =
            (await connection.QueryAsync<IntelligenceStoreResponse>(new CommandDefinition(sql, new { request.CustomerId }, cancellationToken: cancellationToken))).AsList();

        return items;
    }
}

internal sealed class GetIntelligenceStoreQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetIntelligenceStoreQuery, IntelligenceStoreResponse>
{
    public async Task<Result<IntelligenceStoreResponse>> Handle(
        GetIntelligenceStoreQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT s.Id, s.CustomerId, s.Code, s.Name, s.CityId, s.IsActive
            FROM [customers].Stores AS s
            WHERE s.Id = @StoreId;
            """;

        IntelligenceStoreResponse? item =
            await connection.QuerySingleOrDefaultAsync<IntelligenceStoreResponse>(new CommandDefinition(sql, new { request.StoreId }, cancellationToken: cancellationToken));

        return item is null
            ? Result.Failure<IntelligenceStoreResponse>(StoreErrors.NotFound(request.StoreId))
            : item;
    }
}
