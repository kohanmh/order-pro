using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendors;

internal sealed class LookupVendorsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<LookupVendorsQuery, IReadOnlyList<VendorLookupResponse>>
{
    public async Task<Result<IReadOnlyList<VendorLookupResponse>>> Handle(
        LookupVendorsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.VendorIds is null || request.VendorIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<VendorLookupResponse>>(
                Array.Empty<VendorLookupResponse>());
        }

        Guid[] distinctIds = request.VendorIds.Distinct().ToArray();

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            """
            SELECT
                v.[Id]    AS VendorId,
                v.[Name]  AS VendorName,
                vb.[Id]   AS BranchId,
                vb.[Name] AS BranchName
            FROM [pricing].[Vendors] AS v
            INNER JOIN [pricing].[VendorBranches] AS vb
                ON vb.[VendorId] = v.[Id]
            WHERE v.[IsActive] = 1
              AND vb.[IsActive] = 1
              AND v.[Id] IN @Ids
            ORDER BY v.[Name] ASC, vb.[Name] ASC;
            """;

        List<VendorLookupResponse> items = (await connection.QueryAsync<VendorLookupResponse>(
            new CommandDefinition(
                sql,
                new { Ids = distinctIds },
                cancellationToken: cancellationToken)))
            .AsList();

        return Result.Success<IReadOnlyList<VendorLookupResponse>>(items);
    }
}