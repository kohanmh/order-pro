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
            return Result.Success<IReadOnlyList<VendorLookupResponse>>([]);
        }

        Guid[] distinctIds = [.. request.VendorIds.Distinct()];

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
            SELECT
                v.[Id]    AS {nameof(VendorLookupResponse.VendorId)},
                v.[Name]  AS {nameof(VendorLookupResponse.VendorName)},
                vb.[Id]   AS {nameof(VendorLookupResponse.BranchId)},
                vb.[Name] AS {nameof(VendorLookupResponse.BranchName)}
            FROM [pricing].[Vendors] AS v
            INNER JOIN [pricing].[VendorBranches] AS vb
                ON vb.[VendorId] = v.[Id]
            WHERE v.[IsActive] = 1
              AND vb.[IsActive] = 1
              AND v.[Id] IN @Ids
            ORDER BY v.[Name] ASC, vb.[Name] ASC;
            """;

        List<VendorLookupResponse> items = (await connection.QueryAsync<VendorLookupResponse>(
            new CommandDefinition(sql, new { Ids = distinctIds }, cancellationToken: cancellationToken)))
            .AsList();

        return Result.Success<IReadOnlyList<VendorLookupResponse>>(items);
    }
}