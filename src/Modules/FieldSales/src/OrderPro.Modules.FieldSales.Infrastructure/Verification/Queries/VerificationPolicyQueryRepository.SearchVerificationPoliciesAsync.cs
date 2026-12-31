using System.Data;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

using OrderPro.Modules.FieldSales.Application.Verification.Queries.SearchVerificationPolicies;
using OrderPro.Modules.FieldSales.Application.Verification;
using OrderPro.Modules.FieldSales.Application.Verification.Queries;
using OrderPro.Modules.FieldSales.Application.Verification.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.Verification.Queries;

internal sealed partial class VerificationPolicyQueryRepository
{
    public async Task<List<PolicyRow>> SearchVerificationPoliciesAsync(SearchVerificationPoliciesQuery request, string? search, VerificationPolicySearchCursor? cursor, int take, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                p.[Id],
                p.[Name],
                p.[CreatedAtUtc]
            FROM [fieldsales].VisitVerificationPolicies AS p
            WHERE (
                    @Search IS NULL
                    OR LOWER(p.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CreatedAtUtc IS NULL
                    OR p.[CreatedAtUtc] < @CreatedAtUtc
                    OR (
                        p.[CreatedAtUtc] = @CreatedAtUtc
                        AND p.[Id] < @Id
                    )
                  )
            ORDER BY
                p.[CreatedAtUtc] DESC,
                p.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        var parameters = new DynamicParameters(new
                {
                    Search = search,
                    CreatedAtUtc = request.All ? null : cursor?.CreatedAtUtc,
                    Id = request.All ? null : cursor?.Id,
                    Take = take
                });
        parameters.Add("CreatedAtUtc", request.All ? null : cursor?.CreatedAtUtc, DbType.DateTime2);
        var items = (await executor.QueryAsync<PolicyRow>(QueryConsistency.Eventual, "fieldsales.SearchVerificationPolicies.QueryAsync", sql,
                parameters,
                cancellationToken))
            .ToList();
        return items;
    }
}
