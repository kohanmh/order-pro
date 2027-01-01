using System.Net;
// Historical HTTP wire fixture only; never registered by runtime.
using OrderPro.Modules.Ordering.Domain;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.Infrastructure.Http;

internal sealed class EngagementDiscountClient(HttpClient http) : IEngagementDiscountClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<DiscountProductCandidates>> GetProductCandidatesAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        string bearer,
        CancellationToken cancellationToken,
        IReadOnlyList<string>? couponCodes = null,
        Guid? storeId = null) =>
        await LoadProductCandidatesAsync(customerId, customerCategories, storeCategories,
            bearer, couponCodes, storeId, vendorBranchId: null, cancellationToken);

    public Task<Result<DiscountProductCandidates>> GetProductCandidatesForBranchAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        string bearer,
        Guid storeId,
        Guid vendorBranchId,
        CancellationToken cancellationToken,
        IReadOnlyList<string>? couponCodes = null) =>
        LoadProductCandidatesAsync(customerId, customerCategories, storeCategories,
            bearer, couponCodes, storeId, vendorBranchId, cancellationToken);

    private async Task<Result<DiscountProductCandidates>> LoadProductCandidatesAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        string bearer,
        IReadOnlyList<string>? couponCodes,
        Guid? storeId,
        Guid? vendorBranchId,
        CancellationToken cancellationToken)
    {
        if (customerId == Guid.Empty || string.IsNullOrWhiteSpace(bearer) || http.BaseAddress is null)
        {
            return new DiscountProductCandidates([], [], []);
        }

        // One bulk read: with StoreId set, Engagement applies the store offer
        // filter before paging, so a single Page=1 request at the Ordering cap
        // returns the whole eligible pool. The public amazing-candidates
        // default page size (10) is unchanged for its own consumers.
        const int candidatePageSize = 100;
        using HttpRequestMessage request = Authorized(
            HttpMethod.Post,
            "v1/engagement/promotions/amazing-candidates",
            bearer);
        request.Content = JsonContent.Create(
            new
            {
                CustomerId = customerId,
                StoreId = storeId,
                VendorBranchId = vendorBranchId,
                CustomerCategoryIds = customerCategories,
                StoreCategoryIds = storeCategories,
                CouponCodes = couponCodes ?? [],
                Page = 1,
                PageSize = candidatePageSize
            },
            options: Json);

        using HttpResponseMessage response = await http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        CandidateBody? body = await response.Content.ReadFromJsonAsync<CandidateBody>(Json, cancellationToken);
        if (!response.IsSuccessStatusCode || body?.ProductIds is null)
        {
            return Result.Failure<DiscountProductCandidates>(OrderingErrors.DiscountQuoteFailed);
        }

        return new DiscountProductCandidates(
            body.ProductIds.Where(id => id != Guid.Empty).Distinct().ToArray(),
            (body.ComboCandidates ?? [])
                .Where(candidate => candidate.DiscountId != Guid.Empty)
                .Select(candidate => new DiscountComboCandidate(
                    candidate.DiscountId,
                    candidate.Name,
                    candidate.Products
                        .Where(product => product.ProductId != Guid.Empty && product.Quantity >= 0)
                        .Select(product => new DiscountComboProductRequirement(
                            product.ProductId,
                            product.Quantity,
                            product.IsRequired,
                            product.IsExact))
                        .ToArray(),
                    candidate.MinimumDistinctProducts,
                    candidate.MaximumDistinctProducts))
                .Where(candidate => candidate.Products.Count > 0)
                .ToArray(),
            MapVolumeCandidates(body.CartonVolumeCandidates),
            MapVolumeCandidates(body.PieceVolumeCandidates),
            MapVolumeCandidates(body.RialVolumeCandidates));
    }

    private static DiscountCartonVolumeCandidate[] MapVolumeCandidates(
        IReadOnlyList<CartonVolumeCandidateBody>? candidates) =>
        (candidates ?? [])
                .Where(candidate => candidate.DiscountId != Guid.Empty)
                .Select(candidate => new DiscountCartonVolumeCandidate(
                    candidate.DiscountId,
                    candidate.Name,
                    (candidate.ProductIds ?? [])
                        .Where(id => id != Guid.Empty)
                        .Distinct()
                        .ToArray(),
                    (candidate.Tiers ?? [])
                        .Select(tier => new DiscountCartonVolumeTier(
                            tier.MinQuantity,
                            tier.MaxQuantity,
                            tier.MinAmount,
                            tier.Value,
                            tier.ProductIds,
                            tier.CalculationBasis,
                            tier.TierOrder,
                            tier.RewardKind,
                            tier.TierId,
                            tier.MinDistinctProducts,
                            tier.MaxDistinctProducts,
                            tier.MinCartons,
                            tier.MaxCartons,
                            tier.MaxAmount,
                            tier.RewardScope,
                            tier.Products is null
                                ? null
                                : [.. tier.Products.Select(product => new DiscountCartonVolumeTierProduct(
                                    product.ProductId,
                                    product.MinQuantity,
                                    product.MaxQuantity,
                                    product.IsRequired))]))
                        .ToArray(),
                    candidate.IsPercentReward))
                .Where(candidate => candidate.Tiers.Count > 0)
                .ToArray();

    public Task<Result<IReadOnlyList<CartPricePreviewResult>>> PreviewPricesAsync(
        Guid? customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<CartPricePreviewLine> lines,
        string bearer,
        CancellationToken cancellationToken,
        IReadOnlyList<string>? couponCodes = null,
        Guid? storeId = null)
    {
        if (string.IsNullOrWhiteSpace(bearer) || http.BaseAddress is null)
        {
            return Task.FromResult(Result.Success<IReadOnlyList<CartPricePreviewResult>>([]));
        }

        return DiscountSuggestionPreviewBatching.ExecuteAsync(
            lines,
            async (batch, ct) =>
            {
                using HttpRequestMessage request = Authorized(
                    HttpMethod.Post,
                    "v1/engagement/promotions/price-previews",
                    bearer);
                request.Content = JsonContent.Create(
                    new
                    {
                        items = batch.Select(line => new
                        {
                            line.ProductId,
                            line.UnitPriceMinorUnits,
                            line.Quantity,
                            line.PiecesPerCarton,
                            line.CategoryIds,
                            line.VendorId,
                            line.ItemId,
                            line.CorrelationId
                        }),
                        customerId,
                        storeId,
                        customerCategoryIds = customerCategories,
                        storeCategoryIds = storeCategories,
                        couponCodes = couponCodes ?? []
                    },
                    options: Json);

                using HttpResponseMessage response = await http.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    ct);
                PreviewBody[]? body = await response.Content.ReadFromJsonAsync<PreviewBody[]>(Json, ct);
                if (!response.IsSuccessStatusCode || body is null)
                {
                    return Result.Failure<IReadOnlyList<CartPricePreviewResult>>(
                        OrderingErrors.DiscountQuoteFailed);
                }

                return Result.Success<IReadOnlyList<CartPricePreviewResult>>(
                [
                    .. body.Select(item => new CartPricePreviewResult(
                        item.ProductId,
                        item.DiscountPercent,
                        item.SuggestedQuantity,
                        item.ItemId,
                        item.LineDiscountAmountMinorUnits,
                        item.FinalPriceMinorUnits,
                        item.MaxMarginPercent > 0 ? item.MaxMarginPercent : item.DiscountPercent,
                        item.Quantity,
                        item.CorrelationId))
                ]);
            },
            cancellationToken: cancellationToken);
    }

    public async Task<Result<CartPricingBundle>> PriceCartAsync(
        Guid? customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<string> coupons,
        IReadOnlyList<CartPricePreviewLine> previewLines,
        IReadOnlyList<DiscountQuoteLine> quoteLines,
        string bearer,
        CancellationToken cancellationToken,
        Guid? paymentMethodId = null,
        Guid? storeId = null)
    {
        if (previewLines.Count == 0 || string.IsNullOrWhiteSpace(bearer) || http.BaseAddress is null)
        {
            return new CartPricingBundle([], null);
        }

        using HttpRequestMessage request = Authorized(HttpMethod.Post, "v1/engagement/discounts/price-cart", bearer);
        request.Content = JsonContent.Create(new
        {
            customerId,
            storeId,
            customerCategoryIds = customerCategories,
            storeCategoryIds = storeCategories,
            couponCodes = coupons,
            previewItems = previewLines.Select(line => new
            {
                line.ProductId,
                line.UnitPriceMinorUnits,
                line.Quantity,
                line.PiecesPerCarton,
                line.CategoryIds,
                line.VendorId,
                line.ItemId
            }),
            quote = customerId is null || customerId == Guid.Empty
                ? null
                : new
                {
                    CustomerId = customerId,
                    CustomerCategoryIds = customerCategories,
                    StoreCategoryIds = storeCategories,
                    PaymentMethodId = paymentMethodId,
                    CouponCodes = coupons,
                    Lines = quoteLines
                }
        }, options: Json);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<CartPricingBundle>(OrderingErrors.DiscountQuoteTimedOut);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<CartPricingBundle>(OrderingErrors.DiscountQuoteHttpFailed);
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return Result.Failure<CartPricingBundle>(OrderingErrors.DiscountQuoteUnauthorized);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<CartPricingBundle>(OrderingErrors.DiscountQuoteHttpFailed);
            }

            string payload;
            try
            {
                payload = await response.Content.ReadAsStringAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                return Result.Failure<CartPricingBundle>(OrderingErrors.DiscountQuoteTimedOut);
            }
            catch (HttpRequestException)
            {
                return Result.Failure<CartPricingBundle>(OrderingErrors.DiscountQuoteHttpFailed);
            }

            if (string.IsNullOrWhiteSpace(payload))
            {
                return Result.Failure<CartPricingBundle>(OrderingErrors.DiscountQuoteIncomplete);
            }

            PriceCartBody? body;
            try
            {
                body = JsonSerializer.Deserialize<PriceCartBody>(payload, Json);
            }
            catch (JsonException)
            {
                return Result.Failure<CartPricingBundle>(OrderingErrors.DiscountQuoteIncomplete);
            }

            if (body is null)
            {
                return Result.Failure<CartPricingBundle>(OrderingErrors.DiscountQuoteIncomplete);
            }

            return MapPriceCart(body);
        }
    }

    private static Result<CartPricingBundle> MapPriceCart(PriceCartBody body)
    {
        CartPricePreviewResult[] previews = (body.Previews ?? [])
            .Select(item => new CartPricePreviewResult(
                item.ProductId,
                item.DiscountPercent,
                item.SuggestedQuantity,
                item.ItemId,
                item.LineDiscountAmountMinorUnits,
                item.FinalPriceMinorUnits,
                item.MaxMarginPercent > 0 ? item.MaxMarginPercent : item.DiscountPercent))
            .ToArray();
        CheckoutDiscountQuote? quote = body.Quote is null
            ? null
            : new CheckoutDiscountQuote(
                body.Quote.SubtotalMinorUnits,
                body.Quote.DiscountMinorUnits,
                body.Quote.TotalMinorUnits,
                (body.Quote.Applied ?? [])
                    .Select(applied => new AppliedCheckoutDiscount(
                        applied.DiscountId,
                        applied.Name,
                        applied.Code,
                        applied.AmountMinorUnits,
                        applied.ReservedQuantity,
                        (applied.Allocations ?? [])
                            .Select(allocation => new DiscountAllocation(allocation.ItemId, allocation.AmountMinorUnits))
                            .ToArray()))
                    .ToArray())
            {
                VolumeRewards = (body.Quote.VolumeRewards ?? [])
                    .Select(reward => new CheckoutVolumeReward(
                        reward.DiscountId,
                        reward.VendorId,
                        reward.TierId,
                        reward.Basis,
                        reward.RewardKind,
                        reward.Percent,
                        reward.FixedAmountMinorUnits,
                        (reward.GiftOptions ?? [])
                            .Select(option => new CheckoutVolumeGiftOption(
                                option.OptionId,
                                (option.Items ?? [])
                                    .Select(item => new CheckoutVolumeGiftItem(item.ProductId, item.Quantity, item.Unit))
                                    .ToArray()))
                            .ToArray(),
                        reward.Name,
                        reward.TierMinimum,
                        reward.TierOrder,
                        reward.MinDistinctProducts,
                        reward.MaxDistinctProducts,
                        reward.ActualDistinctProducts))
                    .ToArray()
            };
        return new CartPricingBundle(previews, quote);
    }

    public async Task<Result<CheckoutDiscountQuote>> QuoteAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<string> coupons,
        IReadOnlyList<DiscountQuoteLine> lines,
        string bearer,
        CancellationToken cancellationToken,
        Guid? paymentMethodId = null)
    {
        using HttpRequestMessage request = Authorized(HttpMethod.Post, "v1/engagement/discounts/quote", bearer);
        request.Content = JsonContent.Create(new
        {
            CustomerId = (Guid?)customerId,
            CustomerCategoryIds = customerCategories,
            StoreCategoryIds = storeCategories,
            PaymentMethodId = paymentMethodId,
            CouponCodes = coupons,
            Lines = lines
        });

        using HttpResponseMessage response = await http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        CheckoutDiscountQuote? quote =
            await response.Content.ReadFromJsonAsync<CheckoutDiscountQuote>(cancellationToken);
        return !response.IsSuccessStatusCode || quote is null
            ? Result.Failure<CheckoutDiscountQuote>(OrderingErrors.DiscountQuoteFailed)
            : quote;
    }

    public async Task<Result<IReadOnlyList<DiscountQuoteAlternativeResult>>> QuoteAlternativesAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<string> coupons,
        IReadOnlyList<DiscountQuoteAlternative> alternatives,
        string bearer,
        CancellationToken cancellationToken,
        Guid? paymentMethodId = null)
    {
        if (alternatives.Count == 0)
        {
            return Array.Empty<DiscountQuoteAlternativeResult>();
        }

        using HttpRequestMessage request = Authorized(
            HttpMethod.Post,
            "v1/engagement/discounts/quote-alternatives",
            bearer);
        request.Content = JsonContent.Create(new
        {
            CustomerId = (Guid?)customerId,
            CustomerCategoryIds = customerCategories,
            StoreCategoryIds = storeCategories,
            PaymentMethodId = paymentMethodId,
            CouponCodes = coupons,
            Alternatives = alternatives.Select(item => new
            {
                item.Key,
                item.Lines
            })
        });

        using HttpResponseMessage response = await http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        DiscountQuoteAlternativeResult[]? quotes =
            await response.Content.ReadFromJsonAsync<DiscountQuoteAlternativeResult[]>(cancellationToken);
        return !response.IsSuccessStatusCode || quotes is null
            ? Result.Failure<IReadOnlyList<DiscountQuoteAlternativeResult>>(
                OrderingErrors.DiscountQuoteFailed)
            : quotes;
    }

    public async Task<Result<CheckoutDiscountReservation>> ReserveAsync(
        Guid orderId,
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        Guid paymentMethodId,
        IReadOnlyList<string> coupons,
        IReadOnlyList<DiscountQuoteLine> lines,
        string bearer,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = Authorized(HttpMethod.Post, "v1/engagement/discounts/reserve", bearer);
        request.Content = JsonContent.Create(new
        {
            OrderId = orderId,
            IdempotencyKey = $"order:{orderId:N}:discount-reserve",
            Quote = new
            {
                CustomerId = (Guid?)customerId,
                CustomerCategoryIds = customerCategories,
                StoreCategoryIds = storeCategories,
                PaymentMethodId = (Guid?)paymentMethodId,
                CouponCodes = coupons,
                Lines = lines
            }
        });

        using HttpResponseMessage response = await http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<CheckoutDiscountReservation>(
                EngagementDiscountReservationErrors.Map(await ReadProblemCodeAsync(response, cancellationToken)));
        }

        CheckoutDiscountReservation? reservation =
            await response.Content.ReadFromJsonAsync<CheckoutDiscountReservation>(cancellationToken);
        return reservation is null
            ? Result.Failure<CheckoutDiscountReservation>(OrderingErrors.DiscountReservationFailed)
            : reservation;
    }

    public async Task<Result> ReleaseAsync(
        Guid reservationId,
        Guid orderId,
        string bearer,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = Authorized(HttpMethod.Post, "v1/engagement/discounts/release", bearer);
        request.Content = JsonContent.Create(new
        {
            ReservationId = reservationId,
            IdempotencyKey = $"order:{orderId:N}:discount-release"
        });

        using HttpResponseMessage response = await http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        return response.IsSuccessStatusCode ? Result.Success() : Result.Failure(OrderingErrors.DiscountReleaseFailed);
    }

    public async Task<Result> CommitAsync(
        Guid reservationId,
        Guid orderId,
        string bearer,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = Authorized(HttpMethod.Post, "v1/engagement/discounts/commit", bearer);
        request.Content = JsonContent.Create(new
        {
            ReservationId = reservationId,
            IdempotencyKey = $"order:{orderId:N}:discount-commit"
        });

        using HttpResponseMessage response = await http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        return response.IsSuccessStatusCode ? Result.Success() : Result.Failure(OrderingErrors.DiscountCommitFailed);
    }

    private static HttpRequestMessage Authorized(HttpMethod method, string path, string bearer)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        return request;
    }

    private static async Task<string?> ReadProblemCodeAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using JsonDocument document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (document.RootElement.TryGetProperty("title", out JsonElement title)
                && title.ValueKind == JsonValueKind.String)
            {
                return title.GetString();
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    private sealed record PriceCartBody(PreviewBody[]? Previews, QuoteBody? Quote);
    private sealed record QuoteBody(
        long SubtotalMinorUnits,
        long DiscountMinorUnits,
        long TotalMinorUnits,
        AppliedBody[]? Applied,
        VolumeRewardBody[]? VolumeRewards = null);
    private sealed record VolumeRewardBody(
        Guid DiscountId,
        Guid? VendorId,
        Guid TierId,
        string Basis,
        string RewardKind,
        decimal? Percent,
        long? FixedAmountMinorUnits,
        VolumeGiftOptionBody[]? GiftOptions,
        string Name = "",
        decimal? TierMinimum = null,
        int TierOrder = 0,
        int? MinDistinctProducts = null,
        int? MaxDistinctProducts = null,
        int ActualDistinctProducts = 0);
    private sealed record VolumeGiftOptionBody(Guid OptionId, VolumeGiftItemBody[]? Items);
    private sealed record VolumeGiftItemBody(Guid ProductId, int Quantity, string Unit);
    private sealed record AppliedBody(
        Guid DiscountId,
        string Name,
        string Code,
        long AmountMinorUnits,
        int ReservedQuantity,
        AllocationBody[]? Allocations);
    private sealed record AllocationBody(Guid ItemId, long AmountMinorUnits);
    private sealed record PreviewBody(
        Guid ProductId,
        decimal DiscountPercent,
        int SuggestedQuantity,
        Guid ItemId,
        long LineDiscountAmountMinorUnits = 0,
        long FinalPriceMinorUnits = 0,
        decimal MaxMarginPercent = 0,
        int Quantity = 0,
        Guid CorrelationId = default);
    private sealed record CandidateBody(
        IReadOnlyList<Guid> ProductIds,
        IReadOnlyList<ComboCandidateBody>? ComboCandidates = null,
        IReadOnlyList<CartonVolumeCandidateBody>? CartonVolumeCandidates = null,
        int Page = 1,
        int PageSize = 10,
        int TotalCount = 0,
        bool HasNextPage = false,
        IReadOnlyList<CartonVolumeCandidateBody>? PieceVolumeCandidates = null,
        IReadOnlyList<CartonVolumeCandidateBody>? RialVolumeCandidates = null);
    private sealed record CartonVolumeCandidateBody(
        Guid DiscountId,
        string Name,
        IReadOnlyList<Guid>? ProductIds,
        IReadOnlyList<CartonVolumeTierBody>? Tiers,
        bool IsPercentReward = true);
    private sealed record CartonVolumeTierBody(
        decimal? MinQuantity,
        decimal? MaxQuantity,
        decimal MinAmount,
        decimal Value,
        IReadOnlyList<Guid>? ProductIds = null,
        string? CalculationBasis = null,
        int TierOrder = 0,
        string? RewardKind = null,
        Guid TierId = default,
        int? MinDistinctProducts = null,
        int? MaxDistinctProducts = null,
        decimal? MinCartons = null,
        decimal? MaxCartons = null,
        decimal? MaxAmount = null,
        byte RewardScope = 0,
        IReadOnlyList<CartonVolumeTierProductBody>? Products = null);
    private sealed record CartonVolumeTierProductBody(
        Guid ProductId,
        int? MinQuantity,
        int? MaxQuantity,
        bool IsRequired);
    private sealed record ComboCandidateBody(
        Guid DiscountId,
        string Name,
        IReadOnlyList<ComboProductBody> Products,
        int? MinimumDistinctProducts = null,
        int? MaximumDistinctProducts = null);

    private sealed record ComboProductBody(Guid ProductId, int Quantity, bool IsRequired = true, bool IsExact = true);
}