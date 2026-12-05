namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetVendorBranchProductIds;

internal sealed class GetVendorBranchProductIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVendorBranchProductIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetVendorBranchProductIdsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        Guid[] ids =
        [
            .. await connection.QueryAsync<Guid>(new CommandDefinition(
                """
                SELECT DISTINCT vp.ProductId
                FROM [pricing].VendorProducts AS vp
                INNER JOIN [pricing].VendorBranches AS vb ON vb.Id = vp.VendorBranchId
                INNER JOIN [pricing].Vendors AS v ON v.Id = vb.VendorId
                WHERE vp.VendorBranchId = @VendorBranchId
                  AND vp.IsActive = 1
                  AND vb.IsActive = 1
                  AND v.IsActive = 1;
                """,
                new { request.VendorBranchId }, cancellationToken: cancellationToken))
        ];
        return ids;
    }
}
