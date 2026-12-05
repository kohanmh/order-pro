using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunity;

internal sealed class GetSalesOpportunityQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerDirectoryClient customers,
    IUserDirectoryClient users)
    : IQueryHandler<GetSalesOpportunityQuery, SalesOpportunityResponse>
{
    public async Task<Result<SalesOpportunityResponse>> Handle(
        GetSalesOpportunityQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                o.Id,
                o.CustomerId,
                o.StoreId,
                o.UserId,
                o.ProductId,
                o.OpportunityType,
                o.Title,
                o.Reason,
                o.Score,
                o.Status,
                o.MetadataJson,
                o.DetectedAtUtc,
                o.ExpiresAtUtc,
                o.Source,
                o.CreatedAtUtc
            FROM [salesai].Opportunities AS o
            WHERE o.Id = @Id;
            """;

        OpportunityRow? row = await connection.QuerySingleOrDefaultAsync<OpportunityRow>(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<SalesOpportunityResponse>(SalesAiErrors.NotFound);
        }

        Guid[] storeIds = row.StoreId is Guid storeId && storeId != Guid.Empty ? [storeId] : [];
        Guid[] userIds = row.UserId is Guid userId && userId != Guid.Empty ? [userId] : [];

        Task<IReadOnlyDictionary<Guid, string>> customerNamesTask =
            customers.GetCustomerNamesAsync([row.CustomerId], cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> storeNamesTask =
            customers.GetStoreNamesAsync(storeIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> userNamesTask =
            users.GetUserNamesAsync(userIds, cancellationToken);

        await Task.WhenAll(customerNamesTask, storeNamesTask, userNamesTask);

        IReadOnlyDictionary<Guid, string> customerNames = await customerNamesTask;
        IReadOnlyDictionary<Guid, string> storeNames = await storeNamesTask;
        IReadOnlyDictionary<Guid, string> userNames = await userNamesTask;

        return new SalesOpportunityResponse(
            row.Id,
            Named(row.CustomerId, customerNames),
            NamedOrNull(row.StoreId, storeNames),
            NamedOrNull(row.UserId, userNames),
            row.ProductId,
            row.OpportunityType,
            row.Title,
            row.Reason,
            row.Score,
            row.Status,
            row.MetadataJson,
            row.DetectedAtUtc,
            row.ExpiresAtUtc,
            row.Source,
            row.CreatedAtUtc);
    }

    private static SalesOpportunityNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    private static SalesOpportunityNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
        id is Guid value && value != Guid.Empty ? Named(value, names) : null;

    private sealed record OpportunityRow(
        Guid Id,
        Guid CustomerId,
        Guid? StoreId,
        Guid? UserId,
        Guid? ProductId,
        string OpportunityType,
        string Title,
        string Reason,
        decimal Score,
        string Status,
        string MetadataJson,
        DateTime DetectedAtUtc,
        DateTime? ExpiresAtUtc,
        string Source,
        DateTime CreatedAtUtc);
}
