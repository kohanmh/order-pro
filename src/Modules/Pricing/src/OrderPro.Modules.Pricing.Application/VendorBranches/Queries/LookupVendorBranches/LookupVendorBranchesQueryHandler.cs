namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.LookupVendorBranches;

internal sealed class LookupVendorBranchesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<LookupVendorBranchesQuery, IReadOnlyList<VendorBranchLookupResponse>>
{
    public async Task<Result<IReadOnlyList<VendorBranchLookupResponse>>> Handle(
        LookupVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.Ids is null || request.Ids.Count == 0)
        {
            return Result.Success<IReadOnlyList<VendorBranchLookupResponse>>([]);
        }

        Guid[] distinctIds = [.. request.Ids.Distinct()];

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
            SELECT
                b.[Id] AS {nameof(VendorBranchLookupResponse.Id)},
                b.[Name] AS {nameof(VendorBranchLookupResponse.Name)},
                b.[Code] AS {nameof(VendorBranchLookupResponse.Code)},
                v.[Id]   AS {nameof(VendorBranchLookupResponse.VendorId)},
                v.[Name] AS {nameof(VendorBranchLookupResponse.VendorName)},
                b.[IsActive] AS {nameof(VendorBranchLookupResponse.IsActive)}
            FROM [pricing].[VendorBranches] AS b
            INNER JOIN [pricing].[Vendors] AS v ON v.[Id] = b.[VendorId]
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
