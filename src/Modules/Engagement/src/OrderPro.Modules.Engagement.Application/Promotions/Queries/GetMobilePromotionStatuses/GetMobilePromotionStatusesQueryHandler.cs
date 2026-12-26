using MediatR;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatuses;

internal sealed class GetMobilePromotionStatusesQueryHandler(
    ISender sender,
    ICustomerStoreAccessApi customerApi,
    IOrderingPromotionCartApi orderingCartApi)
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

        var result = new List<MobilePromotionStatusBatchItem>(ids.Length);
        foreach (Guid promotionId in ids)
        {
            Result<MobilePromotionStatusResponse> status = await sender.Send(
                new GetMobilePromotionStatusQuery(
                    request.UserId,
                    request.CustomerId,
                    request.StoreId,
                    promotionId,
                    request.CartId,
                    request.CartRowVersion,
                    request.BearerToken,
                    audienceResult.Value,
                    cart,
                    request.PricingUserId,
                    request.IsVisitorSession),
                cancellationToken);
            result.Add(status.IsSuccess
                ? new MobilePromotionStatusBatchItem(promotionId, status.Value, null)
                : new MobilePromotionStatusBatchItem(promotionId, null, status.Error.Code));
        }

        return result;
    }
}
