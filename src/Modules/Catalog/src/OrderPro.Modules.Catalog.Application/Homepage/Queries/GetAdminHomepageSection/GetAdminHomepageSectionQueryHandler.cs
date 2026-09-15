using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSections;
using OrderPro.Modules.Catalog.Domain.Homepage;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSection;

internal sealed class GetAdminHomepageSectionQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminHomepageSectionQuery, HomepageSectionAdminResponse>
{
    public async Task<Result<HomepageSectionAdminResponse>> Handle(
        GetAdminHomepageSectionQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                s.Id,
                s.Title,
                s.DisplayType,
                s.MaxProducts,
                s.CategoryId,
                s.SortOrder,
                s.IsActive,
                s.StartsAtUtc,
                s.EndsAtUtc,
                s.CreatedAtUtc,
                s.UpdatedAtUtc,
                s.RowVersion
            FROM [catalog].HomepageSections AS s
            WHERE s.Id = @Id;
            """;

        SectionRow? row = await connection.QuerySingleOrDefaultAsync<SectionRow>(sql, new { request.Id });
        if (row is null)
        {
            return Result.Failure<HomepageSectionAdminResponse>(HomepageSectionErrors.NotFound(request.Id));
        }

        List<HomepageSectionAdminResponse> mapped =
            await HomepageSectionAdminMapper.MapAsync(connection, [row]);
        return mapped[0];
    }
}
