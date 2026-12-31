using OrderPro.Modules.Ordering.Application.Methods.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Methods;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethod;

internal sealed class GetOrderMethodQueryHandler(IOrderMethodQueryRepository repository)
    : IQueryHandler<GetOrderMethodQuery, OrderMethodDetailResponse>
{
    public async Task<Result<OrderMethodDetailResponse>> Handle(
        GetOrderMethodQuery request,
        CancellationToken cancellationToken)
    {
        string kind = (request.Kind ?? string.Empty).Trim().ToLowerInvariant();

        if (kind is not ("payment" or "delivery"))
        {
            return Result.Failure<OrderMethodDetailResponse>(MethodErrors.KindInvalid);
        }

        if (request.Id == Guid.Empty)
        {
            return Result.Failure<OrderMethodDetailResponse>(MethodErrors.NotFound(request.Id));
        }
        if (kind == "payment")
        {

            PaymentRow? payment = await repository.PaymentDetailAsync(request.Id, cancellationToken);
            if (payment is null)
            {
                return Result.Failure<OrderMethodDetailResponse>(MethodErrors.NotFound(request.Id));
            }

            return new OrderMethodDetailResponse(
                payment.Id,
                "payment",
                payment.Code,
                payment.Name,
                payment.Description,
                payment.SortOrder,
                payment.IsDefault,
                payment.IsActive,
                payment.UsesCustomerCredit,
                payment.UsesWallet,
                payment.CreatedAtUtc,
                payment.UpdatedAtUtc,
                RowVersionParser.ToBase64(payment.RowVersion));
        }

        DeliveryRow? delivery = await repository.DeliveryDetailAsync(request.Id, cancellationToken);
        if (delivery is null)
        {
            return Result.Failure<OrderMethodDetailResponse>(MethodErrors.NotFound(request.Id));
        }

        return new OrderMethodDetailResponse(
            delivery.Id,
            "delivery",
            delivery.Code,
            delivery.Name,
            delivery.Description,
            delivery.SortOrder,
            delivery.IsDefault,
            delivery.IsActive,
            false,
            false,
            delivery.CreatedAtUtc,
            delivery.UpdatedAtUtc,
            RowVersionParser.ToBase64(delivery.RowVersion));
    }

    internal sealed record PaymentRow(
        Guid Id,
        string Code,
        string Name,
        string Description,
        int SortOrder,
        bool IsDefault,
        bool IsActive,
        bool UsesCustomerCredit,
        bool UsesWallet,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        byte[] RowVersion);

    internal sealed record DeliveryRow(
        Guid Id,
        string Code,
        string Name,
        string Description,
        int SortOrder,
        bool IsDefault,
        bool IsActive,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        byte[] RowVersion);
}
