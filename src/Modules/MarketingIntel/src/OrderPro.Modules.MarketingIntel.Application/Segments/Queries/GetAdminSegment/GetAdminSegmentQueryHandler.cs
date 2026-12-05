using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.Segments.Queries.GetAdminSegments;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries.GetAdminSegment;

internal sealed class GetAdminSegmentQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users) : IQueryHandler<GetAdminSegmentQuery, AdminSegmentResponse>
{
    public async Task<Result<AdminSegmentResponse>> Handle(
        GetAdminSegmentQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                s.Id,
                s.Name,
                s.Description,
                s.OwnerId,
                s.Version,
                s.RuleJson,
                s.IsActive,
                s.CreatedAtUtc,
                s.UpdatedAtUtc
            FROM [marketingintel].[Segments] AS s
            WHERE s.Id = @Id;
            """;

        SegmentRow? row = await connection.QuerySingleOrDefaultAsync<SegmentRow>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<AdminSegmentResponse>(MarketingIntelErrors.NotFound);
        }

        NamedRef? owner = null;
        if (row.OwnerId is Guid ownerId)
        {
            IReadOnlyDictionary<Guid, string> names = await users.GetUserNamesAsync([ownerId], cancellationToken);
            names.TryGetValue(ownerId, out string? name);
            owner = new NamedRef(ownerId, name ?? string.Empty);
        }

        return new AdminSegmentResponse(
            row.Id,
            row.Name,
            row.Description,
            owner,
            row.Version,
            row.RuleJson,
            row.IsActive,
            row.CreatedAtUtc,
            row.UpdatedAtUtc);
    }

    private sealed record SegmentRow(
        Guid Id,
        string Name,
        string Description,
        Guid? OwnerId,
        int Version,
        string RuleJson,
        bool IsActive,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc);
}
