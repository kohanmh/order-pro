using Dapper;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.MatchBranchCoverage;

internal sealed class MatchBranchCoverageQueryHandler(
    [FromKeyedServices("pricing-write")] IDbConnectionFactory connections)
    : IQueryHandler<MatchBranchCoverageQuery, IReadOnlyList<BranchCoverageMatchResponse>>
{
    public async Task<Result<IReadOnlyList<BranchCoverageMatchResponse>>> Handle(MatchBranchCoverageQuery request, CancellationToken cancellationToken)
    {
        if (request.Longitude is < -180 or > 180 || request.Latitude is < -90 or > 90)
        {
            return Result.Failure<IReadOnlyList<BranchCoverageMatchResponse>>(Error.Problem("Coverage.InvalidPoint", "مختصات فروشگاه معتبر نیست."));
        }

        const string sql = """
            DECLARE @point geometry = geometry::Point(@Longitude, @Latitude, 4326);
            SELECT v.Id AS VendorId, v.Name AS VendorName, candidates.CandidateCount,
                   CASE WHEN candidates.CandidateCount = 1 THEN candidates.BranchId END AS BranchId,
                   CASE WHEN candidates.CandidateCount = 1 THEN candidates.BranchName END AS BranchName
            FROM [pricing].Vendors v
            CROSS APPLY (
                SELECT COUNT(*) AS CandidateCount, CONVERT(uniqueidentifier, MIN(CONVERT(char(36), b.Id))) AS BranchId,
                       MIN(b.Name) AS BranchName
                FROM [pricing].VendorBranches b
                WHERE b.VendorId = v.Id AND b.IsActive = 1 AND b.PublishedCoverageWkt IS NOT NULL
                  AND geometry::STGeomFromText(b.PublishedCoverageWkt, 4326).STIntersects(@point) = 1
            ) candidates
            WHERE v.IsActive = 1
            ORDER BY v.Name, v.Id;
            """;
        await using System.Data.Common.DbConnection connection = await connections.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<BranchCoverageMatchResponse>(
            new CommandDefinition(sql, new { request.Longitude, request.Latitude }, cancellationToken: cancellationToken))).AsList();
    }
}
