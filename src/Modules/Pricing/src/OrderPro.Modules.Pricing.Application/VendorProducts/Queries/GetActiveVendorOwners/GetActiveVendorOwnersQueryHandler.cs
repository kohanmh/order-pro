using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetActiveVendorOwners;

internal sealed class GetActiveVendorOwnersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetActiveVendorOwnersQuery, IReadOnlyList<ActiveVendorOwnerResponse>>
{
    public async Task<Result<IReadOnlyList<ActiveVendorOwnerResponse>>> Handle(
        GetActiveVendorOwnersQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] productIds = [.. request.ProductIds.Where(id => id != Guid.Empty).Distinct()];
        if (productIds.Length == 0)
        {
            return Array.Empty<ActiveVendorOwnerResponse>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT DISTINCT vp.ProductId, vb.VendorId
            FROM [pricing].VendorProducts AS vp
            INNER JOIN [pricing].VendorBranches AS vb ON vb.Id = vp.VendorBranchId
            WHERE vp.ProductId IN @ProductIds AND vp.IsActive = 1;
            """;

        return (await connection.QueryAsync<ActiveVendorOwnerResponse>(new CommandDefinition(
            sql,
            new { ProductIds = productIds },
            cancellationToken: cancellationToken))).AsList();
    }
}
