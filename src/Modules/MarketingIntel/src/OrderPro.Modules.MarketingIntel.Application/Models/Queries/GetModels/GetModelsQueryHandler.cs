using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Queries.GetModels;

internal sealed class GetModelsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetModelsQuery, PaginatedResult<ModelItemResponse>>
{
    public async Task<Result<PaginatedResult<ModelItemResponse>>> Handle(
        GetModelsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string fromSql =
            """
            FROM [marketingintel].[ModelRegistries] AS m
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), m.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(m.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(m.Version) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(m.Status) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            """;
        var parameters = new
        {
            Search = search,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", parameters, cancellationToken: cancellationToken));

        const string dataSql =
            $"""
            SELECT
                m.Id,
                m.Name,
                m.Version,
                m.Status,
                m.CreatedAtUtc
            {fromSql}
            ORDER BY m.CreatedAtUtc DESC, m.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<ModelRow> rows = (await connection.QueryAsync<ModelRow>(
            new CommandDefinition(
                dataSql,
                parameters,
                cancellationToken: cancellationToken))).AsList();

        List<ModelItemResponse> items =
        [
            .. rows.Select(row => new ModelItemResponse(
                row.Id,
                row.Name,
                row.Version,
                row.Status,
                row.CreatedAtUtc))
        ];

        return new PaginatedResult<ModelItemResponse>(items, page, pageSize, totalCount);
    }

    private sealed record ModelRow(
        Guid Id,
        string Name,
        string Version,
        string Status,
        DateTime CreatedAtUtc);
}
