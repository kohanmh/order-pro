using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Customers;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveProductOffers;

internal sealed class ResolveProductOffersQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomersClient customersClient,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<ResolveProductOffersQuery, ResolvedProductOffersResponse>
{
    public async Task<Result<ResolvedProductOffersResponse>> Handle(
        ResolveProductOffersQuery request,
        CancellationToken cancellationToken)
    {
        if (request.Lines.Count is 0 or > 500
            || request.Lines.Any(x => x.ProductId == Guid.Empty || x.Quantity <= 0))
        {
            return Result.Failure<ResolvedProductOffersResponse>(PricingErrors.ProductOfferRequestInvalid);
        }

        Result<IReadOnlyList<Guid>> branchesResult = await customersClient.GetOrderableVendorBranchIdsAsync(
            request.CustomerId,
            request.StoreId,
            request.AccessToken,
            cancellationToken);

        if (branchesResult.IsFailure)
        {
            return Result.Failure<ResolvedProductOffersResponse>(branchesResult.Error);
        }

        Guid[] allowed = [.. branchesResult.Value.Distinct()];
        Guid[] productIds = [.. request.Lines.Select(x => x.ProductId).Distinct()];
        DateTime atUtc = dateTimeProvider.UtcNow;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        List<OfferRow> offers = [];
        if (allowed.Length > 0 && productIds.Length > 0)
        {
            offers = (await connection.QueryAsync<OfferRow>(
                """
                SELECT
                    vp.Id,
                    vp.ProductId,
                    vp.VendorBranchId,
                    vp.MinimumQuantity,
                    vb.VendorId,
                    vb.Name AS VendorBranchName,
                    v.Name AS VendorName
                FROM [pricing].VendorProducts AS vp
                INNER JOIN [pricing].VendorBranches AS vb ON vb.Id = vp.VendorBranchId
                INNER JOIN [pricing].Vendors AS v ON v.Id = vb.VendorId
                WHERE vp.IsActive = 1
                  AND vb.IsActive = 1
                  AND v.IsActive = 1
                  AND vp.VendorBranchId IN @Allowed
                  AND vp.ProductId IN @ProductIds
                """,
                new { Allowed = allowed, ProductIds = productIds })).AsList();
        }

        List<RestrictionRow> restrictions = [];
        if (offers.Count > 0)
        {
            restrictions = (await connection.QueryAsync<RestrictionRow>(
                """
                SELECT VendorBranchId, Kind, MethodId
                FROM [pricing].VendorBranchMethodRestrictions
                WHERE VendorBranchId IN @Ids
                """,
                new { Ids = offers.Select(x => x.VendorBranchId).Distinct().ToArray() })).AsList();
        }

        var output = new List<ResolvedProductOfferResponse>();
        foreach (ProductOfferLineRequest line in request.Lines)
        {
            var candidates = new List<(OfferRow Offer, EffectivePriceRow Price)>();
            foreach (OfferRow offer in offers.Where(x => x.ProductId == line.ProductId))
            {
                EffectivePriceRow? price = await EffectivePriceSql.ResolveAsync(
                    connection,
                    offer.Id,
                    Math.Max(line.Quantity, offer.MinimumQuantity),
                    request.CustomerId,
                    request.StoreId,
                    atUtc);

                if (price is not null)
                {
                    candidates.Add((offer, price));
                }
            }

            (OfferRow Offer, EffectivePriceRow Price) selected = candidates
                .OrderBy(x => x.Price.Price)
                .ThenBy(x => x.Offer.MinimumQuantity)
                .ThenBy(x => x.Offer.VendorBranchId)
                .ThenBy(x => x.Offer.Id)
                .FirstOrDefault();

            if (selected.Offer is null)
            {
                output.Add(new ResolvedProductOfferResponse(line.ProductId, line.Quantity, null, "offer_unavailable"));
                continue;
            }

            Guid[] payments = Methods(restrictions, selected.Offer.VendorBranchId, nameof(BranchMethodKind.Payment));
            Guid[] deliveries = Methods(restrictions, selected.Offer.VendorBranchId, nameof(BranchMethodKind.Delivery));
            var quote = new VerifiedOfferQuoteResponse(
                selected.Offer.Id,
                selected.Offer.ProductId,
                selected.Offer.VendorId,
                selected.Offer.VendorBranchId,
                selected.Price.Id,
                selected.Price.Price,
                selected.Price.UnitCost,
                "vendor_price",
                $"vendor-price:{selected.Price.Id}",
                selected.Offer.VendorName,
                selected.Offer.VendorBranchName,
                "IRR",
                atUtc,
                selected.Price.ValidFromUtc,
                selected.Price.ValidUntilUtc,
                selected.Offer.MinimumQuantity,
                payments.Length == 0 ? null : payments,
                deliveries.Length == 0 ? null : deliveries);

            output.Add(new ResolvedProductOfferResponse(line.ProductId, line.Quantity, quote, null));
        }

        return new ResolvedProductOffersResponse(output);
    }

    private static Guid[] Methods(IReadOnlyList<RestrictionRow> restrictions, Guid branchId, string kind) =>
        [.. restrictions.Where(x => x.VendorBranchId == branchId && x.Kind == kind).Select(x => x.MethodId).OrderBy(x => x)];

    private sealed record OfferRow(
        Guid Id,
        Guid ProductId,
        Guid VendorBranchId,
        int MinimumQuantity,
        Guid VendorId,
        string VendorBranchName,
        string VendorName);

    private sealed record RestrictionRow(Guid VendorBranchId, string Kind, Guid MethodId);
}
