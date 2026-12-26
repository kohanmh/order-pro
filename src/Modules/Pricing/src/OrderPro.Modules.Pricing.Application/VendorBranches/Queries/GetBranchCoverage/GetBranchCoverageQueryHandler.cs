using Dapper;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Pricing.Domain.VendorBranches;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetBranchCoverage;

internal sealed class GetBranchCoverageQueryHandler(
    [FromKeyedServices("pricing-write")] IDbConnectionFactory connections)
    : IQueryHandler<GetBranchCoverageQuery, IReadOnlyList<BranchCoverageResponse>>
{
    public async Task<Result<IReadOnlyList<BranchCoverageResponse>>> Handle(GetBranchCoverageQuery request, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT b.Id, b.Name, CASE WHEN b.Id = @BranchId THEN b.CoverageDraft END AS Draft,
                   b.PublishedCoverage AS Published, b.CoveragePublishedAtUtc AS PublishedAtUtc,
                   b.CoveragePublishedBy AS PublishedBy
            FROM [pricing].VendorBranches b
            WHERE b.VendorId = (SELECT VendorId FROM [pricing].VendorBranches WHERE Id = @BranchId)
              AND (b.Id = @BranchId OR b.PublishedCoverage IS NOT NULL)
            ORDER BY b.Name;
            """;
        await using System.Data.Common.DbConnection connection = await connections.OpenConnectionAsync(cancellationToken);
        List<BranchCoverageResponse> rows = (await connection.QueryAsync<BranchCoverageResponse>(
            new CommandDefinition(sql, new { request.BranchId }, cancellationToken: cancellationToken))).AsList();
        if (rows.Count == 0)
        {
            return Result.Failure<IReadOnlyList<BranchCoverageResponse>>(VendorBranchErrors.NotFound(request.BranchId));
        }

        List<BranchCoverageResponse> mapped = rows.ConvertAll(row => row.PublishedAtUtc is DateTime published
            ? row with { PublishedAtUtc = DateTime.SpecifyKind(published, DateTimeKind.Utc) }
            : row);
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return mapped;
        }

        return mapped
            .Where(row =>
                row.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || row.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }
}
