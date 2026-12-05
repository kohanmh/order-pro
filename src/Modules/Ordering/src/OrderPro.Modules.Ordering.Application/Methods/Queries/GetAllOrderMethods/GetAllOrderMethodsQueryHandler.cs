using OrderPro.Modules.Ordering.Domain.Methods;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.GetAllOrderMethods;

internal sealed class GetAllOrderMethodsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAllOrderMethodsQuery, IReadOnlyList<OrderMethodLookupResponse>>
{
    public async Task<Result<IReadOnlyList<OrderMethodLookupResponse>>> Handle(
        GetAllOrderMethodsQuery request,
        CancellationToken cancellationToken)
    {
        string kind = (request.Kind ?? string.Empty).Trim().ToLowerInvariant();
        if (kind is not ("payment" or "delivery"))
        {
            return Result.Failure<IReadOnlyList<OrderMethodLookupResponse>>(MethodErrors.KindInvalid);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        if (kind == "payment")
        {
            const string sql =
                """
                SELECT
                    m.[Id],
                    m.[Name]
                FROM [ordering].PaymentMethods AS m
                WHERE m.[IsActive]=1
                ORDER BY m.[IsDefault] DESC, m.[SortOrder];
                """;

            return (await connection.QueryAsync<OrderMethodLookupResponse>(
                new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();
        }

        const string deliverySql =
            """
            SELECT
                m.[Id],
                m.[Name]
            FROM [ordering].DeliveryMethods AS m
            WHERE m.[IsActive]=1
            ORDER BY m.[IsDefault] DESC, m.[SortOrder];
            """;

        return (await connection.QueryAsync<OrderMethodLookupResponse>(
            new CommandDefinition(deliverySql, cancellationToken: cancellationToken))).AsList();
    }
}
