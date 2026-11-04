using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendorBranches;

internal sealed class LookupVendorBranchesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<LookupVendorBranchesQuery, IReadOnlyList<VendorBranchLookupResponse>>
{
    public async Task<Result<IReadOnlyList<VendorBranchLookupResponse>>> Handle(
        LookupVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.Ids is null || request.Ids.Count == 0)
        {
            return Result.Success<IReadOnlyList<VendorBranchLookupResponse>>(
                Array.Empty<VendorBranchLookupResponse>());
        }

        Guid[] distinctIds = request.Ids.Distinct().ToArray();

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            """
            SELECT
                b.[Id],
                b.[Name],
                b.[Code],
                v.[Id]   AS VendorId,
                v.[Name] AS VendorName,
                b.[IsActive]
            FROM [pricing].[VendorBranches] AS b
            INNER JOIN [pricing].[Vendors] AS v
                ON v.[Id] = b.[VendorId]
            WHERE b.[Id] IN @Ids;
            """;

        List<VendorBranchLookupResponse> items = (await connection.QueryAsync<VendorBranchLookupResponse>(
            new CommandDefinition(
                sql,
                new { Ids = distinctIds },
                cancellationToken: cancellationToken)))
            .AsList();

        return Result.Success<IReadOnlyList<VendorBranchLookupResponse>>(items);
    }
}
