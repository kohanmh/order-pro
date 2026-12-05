using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;
using OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.GetOffer;

internal sealed class GetOfferQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerDirectoryClient customers,
    ICatalogProductClient catalog,
    IUserDirectoryClient users) : IQueryHandler<GetOfferQuery, OfferResponse>
{
    public async Task<Result<OfferResponse>> Handle(GetOfferQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                o.Id,
                o.CustomerId,
                o.StoreId,
                o.UserId,
                o.PolicyId,
                o.OpportunityId,
                o.ProductId,
                o.OfferKind,
                o.TermsJson,
                o.Amount,
                o.ListPrice,
                o.DiscountPercent,
                o.SuggestedQuantity,
                o.Pitch,
                o.Reason,
                o.Status,
                o.ApprovalStatus,
                o.ExpiresAtUtc,
                o.PresentedAtUtc,
                o.AcceptedAtUtc,
                o.AppliedAtUtc,
                o.CreatedAtUtc,
                o.UpdatedAtUtc,
                p.Name AS PolicyName,
                p.Code AS PolicyCode,
                opp.Title AS OpportunityTitle
            FROM [salesai].Offers AS o
            LEFT JOIN [salesai].Policies AS p ON p.Id = o.PolicyId
            LEFT JOIN [salesai].Opportunities AS opp ON opp.Id = o.OpportunityId
            WHERE o.Id = @Id;
            """;

        OfferRow? row = await connection.QuerySingleOrDefaultAsync<OfferRow>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<OfferResponse>(SalesAiErrors.NotFound);
        }

        Guid[] storeIds = row.StoreId is Guid storeId && storeId != Guid.Empty ? [storeId] : [];
        Guid[] productIds = row.ProductId != Guid.Empty ? [row.ProductId] : [];
        Guid[] userIds = row.UserId is Guid userId && userId != Guid.Empty ? [userId] : [];

        Task<IReadOnlyDictionary<Guid, string>> customerNamesTask =
            customers.GetCustomerNamesAsync([row.CustomerId], cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> storeNamesTask =
            customers.GetStoreNamesAsync(storeIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> productNamesTask =
            catalog.GetProductNamesAsync(productIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> userNamesTask =
            users.GetUserNamesAsync(userIds, cancellationToken);

        await Task.WhenAll(customerNamesTask, storeNamesTask, productNamesTask, userNamesTask);

        IReadOnlyDictionary<Guid, string> customerNames = await customerNamesTask;
        IReadOnlyDictionary<Guid, string> storeNames = await storeNamesTask;
        IReadOnlyDictionary<Guid, string> productNames = await productNamesTask;
        IReadOnlyDictionary<Guid, string> userNames = await userNamesTask;

        string policyName = string.IsNullOrWhiteSpace(row.PolicyName) ? row.PolicyCode ?? string.Empty : row.PolicyName;

        return new OfferResponse(
            row.Id,
            Named(row.CustomerId, customerNames),
            NamedOrNull(row.StoreId, storeNames),
            NamedOrNull(row.ProductId, productNames),
            NamedOrNull(row.PolicyId, policyName),
            NamedOrNull(row.UserId, userNames),
            NamedOrNull(row.OpportunityId, row.OpportunityTitle ?? string.Empty),
            OfferLabels.KindToPersian(row.OfferKind),
            row.TermsJson,
            row.Amount,
            row.ListPrice,
            row.DiscountPercent,
            row.SuggestedQuantity,
            row.Pitch,
            row.Reason,
            OfferLabels.StatusToPersian(row.Status),
            OfferLabels.ApprovalToPersian(row.ApprovalStatus),
            row.ExpiresAtUtc,
            row.PresentedAtUtc,
            row.AcceptedAtUtc,
            row.AppliedAtUtc,
            row.CreatedAtUtc,
            row.UpdatedAtUtc);
    }

    private static OfferNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    private static OfferNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
        id is Guid value && value != Guid.Empty ? Named(value, names) : null;

    private static OfferNamedRef? NamedOrNull(Guid? id, string name) =>
        id is Guid value && value != Guid.Empty ? new OfferNamedRef(value, name) : null;

    private sealed record OfferRow(
        Guid Id,
        Guid CustomerId,
        Guid? StoreId,
        Guid? UserId,
        Guid? PolicyId,
        Guid? OpportunityId,
        Guid ProductId,
        string OfferKind,
        string TermsJson,
        decimal Amount,
        decimal ListPrice,
        decimal DiscountPercent,
        int SuggestedQuantity,
        string Pitch,
        string Reason,
        string Status,
        string ApprovalStatus,
        DateTime? ExpiresAtUtc,
        DateTime? PresentedAtUtc,
        DateTime? AcceptedAtUtc,
        DateTime? AppliedAtUtc,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        string? PolicyName,
        string? PolicyCode,
        string? OpportunityTitle);
}
