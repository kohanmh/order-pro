using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.DiscountAudienceDirectory;

internal sealed class AudienceDirectoryQueryHandler(IDbConnectionFactory factory)
    : IQueryHandler<AudienceDirectoryQuery, IReadOnlyList<AudienceDirectoryRow>>
{
    // Expand restricted plans from the narrowest available target, not a plan × customer scan.
    // Code lookup and the public directory start from Customers instead.
    private const string Restricted = """
        CROSS APPLY (
            SELECT x.Id FROM OPENJSON(a.Customers) WITH (Id uniqueidentifier '$') x
            UNION
            SELECT m.CustomerId FROM OPENJSON(a.Groups) WITH (Id uniqueidentifier '$') x
            JOIN [customers].CustomerCategoryMemberships m ON m.CategoryId = x.Id
            WHERE a.Customers = '[]'
            UNION
            SELECT s.CustomerId FROM OPENJSON(a.StoreGroups) WITH (Id uniqueidentifier '$') x
            JOIN [customers].StoreCategoryMemberships g ON g.CategoryId = x.Id
            JOIN [customers].Stores s ON s.Id = g.StoreId
            WHERE a.Customers = '[]' AND a.Groups = '[]'
        ) candidate
        """;

    private const string Scope = """
        FROM OPENJSON(@Scopes) WITH (
            Id uniqueidentifier, Vendors nvarchar(max) AS JSON, Customers nvarchar(max) AS JSON,
            Groups nvarchar(max) AS JSON, StoreGroups nvarchar(max) AS JSON
        ) AS a
        """;

    // Conditions on different dimensions intersect. Both store conditions must hold at the same store.
    private const string Membership = """
        WHERE c.IsDeleted = 0 AND c.IsActive = 1
          AND (@ExactCode IS NULL OR c.Code = @ExactCode)
          AND (@Search = '' OR CHARINDEX(@Search, c.Code) > 0 OR CHARINDEX(@Search, c.Name) > 0)
          AND (@Restricted = 1 OR a.Customers = '[]' OR c.Id IN (
              SELECT Id FROM OPENJSON(a.Customers) WITH (Id uniqueidentifier '$')))
          AND ((@Restricted = 1 AND a.Customers = '[]') OR a.Groups = '[]' OR EXISTS (
              SELECT 1 FROM [customers].CustomerCategoryMemberships m
              WHERE m.CustomerId = c.Id AND m.CategoryId IN (
                  SELECT Id FROM OPENJSON(a.Groups) WITH (Id uniqueidentifier '$'))))
          AND ((a.Vendors = '[]' AND a.StoreGroups = '[]') OR EXISTS (
              SELECT 1 FROM [customers].Stores s
              WHERE s.CustomerId = c.Id AND s.IsActive = 1
                AND (a.Vendors = '[]' OR EXISTS (
                    SELECT 1 FROM [customers].StoreVendorBranches b
                    WHERE b.StoreId = s.Id AND b.VendorId IN (
                        SELECT Id FROM OPENJSON(a.Vendors) WITH (Id uniqueidentifier '$'))))
                AND (a.StoreGroups = '[]' OR EXISTS (
                    SELECT 1 FROM [customers].StoreCategoryMemberships g
                    WHERE g.StoreId = s.Id AND g.CategoryId IN (
                        SELECT Id FROM OPENJSON(a.StoreGroups) WITH (Id uniqueidentifier '$'))))))
        """;

    // Large explicit lists have poor OPENJSON cardinality estimates. Deduplicate
    // customers who have multiple active stores for the same vendor.
    internal const string DirectVendorCountSql = """
        SELECT a.Id, COUNT(DISTINCT c.Id) AS Total, '' AS Code, '' AS Name
        FROM OPENJSON(@Scopes) WITH (
            Id uniqueidentifier, Vendors nvarchar(max) AS JSON, Customers nvarchar(max) AS JSON
        ) a
        CROSS APPLY OPENJSON(a.Vendors) WITH (VendorId uniqueidentifier '$') v
        CROSS APPLY OPENJSON(a.Customers) WITH (CustomerId uniqueidentifier '$') x
        INNER HASH JOIN [customers].Customers c ON c.Id = x.CustomerId AND c.IsActive = 1 AND c.IsDeleted = 0
        INNER HASH JOIN [customers].Stores s ON s.CustomerId = c.Id AND s.IsActive = 1
        INNER HASH JOIN [customers].StoreVendorBranches b ON b.StoreId = s.Id AND b.VendorId = v.VendorId
        GROUP BY a.Id OPTION (RECOMPILE);
        """;

    public async Task<Result<IReadOnlyList<AudienceDirectoryRow>>> Handle(
        AudienceDirectoryQuery request, CancellationToken cancellationToken)
    {
        bool restricted = request.Limit == 0 && request.ExactCode is null;
        string source = restricted
            ? $"{Scope} {Restricted} JOIN [customers].Customers c ON c.Id = candidate.Id"
            : $"{Scope} CROSS JOIN [customers].Customers c";
        string sql = request.Limit == 0
            ? $"SELECT a.Id, COUNT(*) AS Total, '' AS Code, '' AS Name {source} {Membership} GROUP BY a.Id OPTION (RECOMPILE);"
            : $"SELECT c.Id, 0 AS Total, c.Code, c.Name {source} {Membership} ORDER BY c.Code, c.Id OFFSET @Offset ROWS FETCH NEXT @Limit ROWS ONLY OPTION (RECOMPILE);";
        if (restricted && request.DirectVendorCount)
        {
            sql = DirectVendorCountSql;
        }

        await using DbConnection connection = await factory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<AudienceDirectoryRow>(new CommandDefinition(
            sql, new { request.Scopes, request.ExactCode, request.Search, request.Offset, request.Limit, Restricted = restricted }, cancellationToken: cancellationToken))).AsList();
    }
}
