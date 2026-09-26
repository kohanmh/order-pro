using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAllVendorBranches;

internal sealed class GetAllVendorBranchesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAllVendorBranchesQuery, IReadOnlyList<VendorBranchLookupResponse>>
{
    public async Task<Result<IReadOnlyList<VendorBranchLookupResponse>>> Handle(
        GetAllVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            """
            SELECT
                vb.[Id],
                vb.[Name],
                vb.[Code]
            FROM [pricing].VendorBranches AS vb
            WHERE vb.[IsActive] = 1
            ORDER BY vb.[Name] ASC;
            """;

        List<VendorBranchLookupResponse> items = (await connection.QueryAsync<VendorBranchLookupResponse>(
            new CommandDefinition(sql, cancellationToken: cancellationToken)))
            .AsList();

        return items;
    }
}
