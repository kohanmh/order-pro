using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatuses;

internal sealed class GetMobilePromotionStatusesQueryHandler(
    ICustomerStoreAccessApi customerApi,
    IOrderingPromotionCartApi orderingCartApi,
    IPromotionStatusEvaluator evaluator)
    : IQueryHandler<GetMobilePromotionStatusesQuery, IReadOnlyList<MobilePromotionStatusBatchItem>>
{
    public async Task<Result<IReadOnlyList<MobilePromotionStatusBatchItem>>> Handle(
        GetMobilePromotionStatusesQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] ids = request.PromotionIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .Take(100)
            .ToArray();
        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlyList<MobilePromotionStatusBatchItem>>([]);
        }

        CustomerStorefrontAudienceLookup audienceLookup = await customerApi.GetStorefrontAudienceAsync(
            request.UserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        Result<CustomerStorefrontAudience> audienceResult =
            GetMobilePromotionsQueryHandler.ResolveAudience(audienceLookup);
        if (audienceResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<MobilePromotionStatusBatchItem>>(audienceResult.Error);
        }

        PromotionCartSnapshot? cart = null;
        if (request.CartId is Guid cartId)
        {
            if (string.IsNullOrWhiteSpace(request.CartRowVersion))
            {
                return Result.Failure<IReadOnlyList<MobilePromotionStatusBatchItem>>(
                    DiscountErrors.InvalidRowVersion);
            }

            Result<PromotionCartSnapshot> cartResult = await orderingCartApi.GetLatestAsync(
                request.UserId,
                request.CustomerId,
                request.StoreId,
                cartId,
                request.BearerToken,
                request.PricingUserId,
                request.IsVisitorSession,
                cancellationToken);
            if (cartResult.IsFailure)
            {
                return Result.Failure<IReadOnlyList<MobilePromotionStatusBatchItem>>(cartResult.Error);
            }

            cart = cartResult.Value;
        }

        IReadOnlyList<(Guid PromotionId, Result<MobilePromotionStatusResponse> Result)> evaluated =
            await evaluator.EvaluateManyAsync(
                request.UserId,
                request.CustomerId,
                request.StoreId,
                ids,
                audienceResult.Value,
                cart,
                cancellationToken);

        var result = new List<MobilePromotionStatusBatchItem>(ids.Length);
        var byId = evaluated.ToDictionary(item => item.PromotionId, item => item.Result);
        foreach (Guid promotionId in ids)
        {
            if (!byId.TryGetValue(promotionId, out Result<MobilePromotionStatusResponse>? status))
            {
                result.Add(new MobilePromotionStatusBatchItem(
                    promotionId, null, DiscountErrors.NotFound(promotionId).Code));
                continue;
            }

            result.Add(status.IsSuccess
                ? new MobilePromotionStatusBatchItem(promotionId, status.Value, null)
                : new MobilePromotionStatusBatchItem(promotionId, null, status.Error.Code));
        }

        return result;
    }
}
