using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;
using OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefings;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefing;

internal sealed class GetBriefingQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users) : IQueryHandler<GetBriefingQuery, BriefingResponse>
{
    public async Task<Result<BriefingResponse>> Handle(GetBriefingQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                b.Id,
                b.VisitorUserId,
                b.CreatedBy,
                b.BriefingDate,
                b.Title,
                b.Notes,
                b.Body,
                b.RevenueTarget,
                b.MaxDiscountPercent,
                b.PushBrandsJson,
                b.PushProductIdsJson,
                b.MandatoryProductIdsJson,
                b.PromoOfWeek,
                b.PriorityCustomerIdsJson,
                b.PriorityStoreIdsJson,
                b.IsPublished,
                b.CreatedAtUtc,
                b.UpdatedAtUtc
            FROM [salesai].Briefings AS b
            WHERE b.Id = @Id;
            """;

        BriefingRow? row = await connection.QuerySingleOrDefaultAsync<BriefingRow>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<BriefingResponse>(SalesAiErrors.NotFound);
        }

        Guid[] userIds =
        [
            .. new[] { row.VisitorUserId, row.CreatedBy ?? Guid.Empty }
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
        IReadOnlyDictionary<Guid, string> names = await users.GetUserNamesAsync(userIds, cancellationToken);

        return new BriefingResponse(
            row.Id,
            Named(row.VisitorUserId, names),
            NamedOrNull(row.CreatedBy, names),
            DateOnly.FromDateTime(row.BriefingDate),
            row.Title,
            row.Notes,
            row.Body,
            row.RevenueTarget,
            row.MaxDiscountPercent,
            row.PushBrandsJson,
            row.PushProductIdsJson,
            row.MandatoryProductIdsJson,
            row.PromoOfWeek,
            row.PriorityCustomerIdsJson,
            row.PriorityStoreIdsJson,
            row.IsPublished,
            row.CreatedAtUtc,
            row.UpdatedAtUtc);
    }

    private static BriefingNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    private static BriefingNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
        id is Guid value && value != Guid.Empty ? Named(value, names) : null;

    private sealed record BriefingRow(
        Guid Id,
        Guid VisitorUserId,
        Guid? CreatedBy,
        DateTime BriefingDate,
        string Title,
        string Notes,
        string Body,
        decimal RevenueTarget,
        decimal? MaxDiscountPercent,
        string PushBrandsJson,
        string PushProductIdsJson,
        string MandatoryProductIdsJson,
        string PromoOfWeek,
        string PriorityCustomerIdsJson,
        string PriorityStoreIdsJson,
        bool IsPublished,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc);
}
