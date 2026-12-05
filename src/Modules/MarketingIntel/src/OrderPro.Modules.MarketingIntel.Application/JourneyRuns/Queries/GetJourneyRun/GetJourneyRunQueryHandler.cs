using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.ListJourneyRuns;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.GetJourneyRun;

internal sealed class GetJourneyRunQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users,
    IHostDirectory host) : IQueryHandler<GetJourneyRunQuery, JourneyRunResponse>
{
    public async Task<Result<JourneyRunResponse>> Handle(GetJourneyRunQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                r.Id,
                r.JourneyId,
                j.Name AS JourneyName,
                r.UserId,
                r.CustomerId,
                r.Status,
                r.Step,
                r.WaitUntilUtc,
                r.ContextJson,
                r.CreatedAtUtc,
                r.UpdatedAtUtc
            FROM [marketingintel].[JourneyRuns] AS r
            LEFT JOIN [marketingintel].[Journeys] AS j ON j.Id = r.JourneyId
            WHERE r.Id = @Id;
            """;

        JourneyRunRow? row = await connection.QuerySingleOrDefaultAsync<JourneyRunRow>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<JourneyRunResponse>(MarketingIntelErrors.NotFound);
        }

        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync([row.UserId], cancellationToken);
        IReadOnlyDictionary<Guid, string> customerNames = await ListJourneyRunsQueryHandler.LoadCustomerNamesAsync(
            host,
            row.CustomerId is Guid customerId ? [customerId] : [],
            cancellationToken);

        return new JourneyRunResponse(
            row.Id,
            ListJourneyRunsQueryHandler.Named(row.UserId, userNames),
            new JourneyRunNamedRef(row.JourneyId, row.JourneyName ?? string.Empty),
            ListJourneyRunsQueryHandler.NamedOrNull(row.CustomerId, customerNames),
            row.Status,
            row.Step,
            row.WaitUntilUtc,
            row.ContextJson,
            row.CreatedAtUtc,
            row.UpdatedAtUtc);
    }

    private sealed record JourneyRunRow(
        Guid Id,
        Guid JourneyId,
        string? JourneyName,
        Guid UserId,
        Guid? CustomerId,
        string Status,
        string Step,
        DateTime? WaitUntilUtc,
        string ContextJson,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc);
}
