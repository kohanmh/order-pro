using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Audit.Queries;

internal sealed class ListAuditQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<ListAuditQuery, IReadOnlyList<ListedAudit>>
{
    public async Task<Result<IReadOnlyList<ListedAudit>>> Handle(ListAuditQuery request, CancellationToken cancellationToken)
    {
        int take = request.Take < 1 ? 50 : Math.Min(request.Take, 200);
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (@Take)
                a.Id,
                a.ActorId,
                a.Action,
                a.Subject,
                a.OccurredAtUtc
            FROM [marketingintel].[AuditLogs] AS a
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), a.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), a.ActorId) LIKE N'%' + @Search + N'%'
                    OR LOWER(a.Action) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(a.Subject) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY a.OccurredAtUtc DESC, a.Id DESC;
            """;

        List<ListedAudit> rows = (await connection.QueryAsync<ListedAudit>(
            new CommandDefinition(sql, new { Take = take, Search = search }, cancellationToken: cancellationToken))).AsList();
        return rows;
    }
}
