using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Domain.Methods;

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

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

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
                  AND (
                        @Search IS NULL
                        OR CONVERT(nvarchar(36), m.[Id]) LIKE N'%' + @Search + N'%'
                        OR LOWER(m.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                      )
                ORDER BY m.[IsDefault] DESC, m.[SortOrder];
                """;

            return (await connection.QueryAsync<OrderMethodLookupResponse>(
                new CommandDefinition(sql, new { Search = search }, cancellationToken: cancellationToken))).AsList();
        }

        const string deliverySql =
            """
            SELECT
                m.[Id],
                m.[Name]
            FROM [ordering].DeliveryMethods AS m
            WHERE m.[IsActive]=1
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), m.[Id]) LIKE N'%' + @Search + N'%'
                    OR LOWER(m.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY m.[IsDefault] DESC, m.[SortOrder];
            """;

        return (await connection.QueryAsync<OrderMethodLookupResponse>(
            new CommandDefinition(deliverySql, new { Search = search }, cancellationToken: cancellationToken))).AsList();
    }
}
