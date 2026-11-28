using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.Methods;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Methods.Commands.SaveOrderMethod;

internal sealed class SaveOrderMethodCommandHandler(
    IPaymentMethodRepository payments,
    IDeliveryMethodRepository deliveries,
    IRoutingOperationRepository operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<SaveOrderMethodCommand, OrderMethodResponse>
{
    public async Task<Result<OrderMethodResponse>> Handle(
        SaveOrderMethodCommand request,
        CancellationToken cancellationToken)
    {
        string kind = request.Kind.Trim().ToLowerInvariant();
        if (kind is not ("payment" or "delivery"))
        {
            return Result.Failure<OrderMethodResponse>(MethodErrors.KindInvalid);
        }

        Result<EvaluatedIdempotency> evaluated = await OrderingIdempotency.EvaluateAsync(
            operations,
            "save_" + kind + "_method",
            request.IdempotencyKey,
            new
            {
                kind,
                id = request.MethodId,
                Code = request.Code.Trim().ToLowerInvariant(),
                request.Name,
                request.Description,
                request.SortOrder,
                request.IsDefault,
                request.IsActive,
                request.UsesCustomerCredit,
                request.UsesWallet
            },
            cancellationToken);
        if (evaluated.IsFailure)
        {
            return Result.Failure<OrderMethodResponse>(evaluated.Error);
        }

        if (evaluated.Value.ShouldReplay)
        {
            return await LoadAsync(kind, evaluated.Value.ResourceId, true, cancellationToken);
        }

        DateTime now = clock.UtcNow;
        Result<OrderMethodResponse> saved = kind == "payment"
            ? await SavePaymentAsync(request, now, cancellationToken)
            : await SaveDeliveryAsync(request, now, cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        OrderingIdempotency.Claim(
            operations,
            evaluated.Value,
            "save_" + kind + "_method",
            saved.Value.Id,
            now);

        Result persist = await unitOfWork.SaveAsync(
            MethodErrors.ConcurrencyConflict,
            MethodErrors.Conflict,
            cancellationToken);

        return persist.IsFailure
            ? Result.Failure<OrderMethodResponse>(persist.Error)
            : saved;
    }

    private async Task<Result<OrderMethodResponse>> SavePaymentAsync(
        SaveOrderMethodCommand request,
        DateTime now,
        CancellationToken cancellationToken)
    {
        PaymentMethod item;
        if (request.MethodId.HasValue)
        {
            PaymentMethod? existing = await payments.GetAsync(request.MethodId.Value, cancellationToken);
            if (existing is null)
            {
                return Result.Failure<OrderMethodResponse>(MethodErrors.NotFound(request.MethodId.Value));
            }

            Result version = RowVersionParser.EnsureMatch(existing.RowVersion, request.RowVersion);
            if (version.IsFailure)
            {
                return Result.Failure<OrderMethodResponse>(version.Error);
            }

            if (!existing.Code.Equals(request.Code.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return Result.Failure<OrderMethodResponse>(MethodErrors.CodeImmutable);
            }

            Result configured = existing.Configure(
                request.Name,
                request.Description,
                request.SortOrder,
                request.IsDefault,
                request.IsActive,
                now);
            if (configured.IsFailure)
            {
                return Result.Failure<OrderMethodResponse>(configured.Error);
            }

            Result funding = existing.ConfigureFunding(request.UsesCustomerCredit, request.UsesWallet);
            if (funding.IsFailure)
            {
                return Result.Failure<OrderMethodResponse>(funding.Error);
            }

            item = existing;
        }
        else
        {
            Result<PaymentMethod> created = PaymentMethod.Create(
                request.Code,
                request.Name,
                request.Description,
                request.SortOrder,
                request.IsDefault,
                request.IsActive,
                request.UsesCustomerCredit,
                request.UsesWallet,
                now);
            if (created.IsFailure)
            {
                return Result.Failure<OrderMethodResponse>(created.Error);
            }

            PaymentMethod? duplicate = await payments.GetByCodeAsync(created.Value.Code, cancellationToken);
            if (duplicate is not null)
            {
                return Result.Failure<OrderMethodResponse>(MethodErrors.CodeAlreadyExists);
            }

            item = created.Value;
            payments.Insert(item);
        }

        if (request.IsDefault)
        {
            IReadOnlyList<PaymentMethod> methods = await payments.ListAsync(cancellationToken);
            OrderMethodDefaultPolicy.ReplacePayments(methods.Append(item).DistinctBy(x => x.Id), item, now);
        }

        return OrderMethodMaps.Payment(item, false);
    }

    private async Task<Result<OrderMethodResponse>> SaveDeliveryAsync(
        SaveOrderMethodCommand request,
        DateTime now,
        CancellationToken cancellationToken)
    {
        DeliveryMethod item;
        if (request.MethodId.HasValue)
        {
            DeliveryMethod? existing = await deliveries.GetAsync(request.MethodId.Value, cancellationToken);
            if (existing is null)
            {
                return Result.Failure<OrderMethodResponse>(MethodErrors.NotFound(request.MethodId.Value));
            }

            Result version = RowVersionParser.EnsureMatch(existing.RowVersion, request.RowVersion);
            if (version.IsFailure)
            {
                return Result.Failure<OrderMethodResponse>(version.Error);
            }

            if (!existing.Code.Equals(request.Code.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return Result.Failure<OrderMethodResponse>(MethodErrors.CodeImmutable);
            }

            Result configured = existing.Configure(
                request.Name,
                request.Description,
                request.SortOrder,
                request.IsDefault,
                request.IsActive,
                now);
            if (configured.IsFailure)
            {
                return Result.Failure<OrderMethodResponse>(configured.Error);
            }

            item = existing;
        }
        else
        {
            Result<DeliveryMethod> created = DeliveryMethod.Create(
                request.Code,
                request.Name,
                request.Description,
                request.SortOrder,
                request.IsDefault,
                request.IsActive,
                now);
            if (created.IsFailure)
            {
                return Result.Failure<OrderMethodResponse>(created.Error);
            }

            DeliveryMethod? duplicate = await deliveries.GetByCodeAsync(created.Value.Code, cancellationToken);
            if (duplicate is not null)
            {
                return Result.Failure<OrderMethodResponse>(MethodErrors.CodeAlreadyExists);
            }

            item = created.Value;
            deliveries.Insert(item);
        }

        if (request.IsDefault)
        {
            IReadOnlyList<DeliveryMethod> methods = await deliveries.ListAsync(cancellationToken);
            OrderMethodDefaultPolicy.ReplaceDeliveries(methods.Append(item).DistinctBy(x => x.Id), item, now);
        }

        return OrderMethodMaps.Delivery(item, false);
    }

    private async Task<Result<OrderMethodResponse>> LoadAsync(
        string kind,
        Guid id,
        bool replayed,
        CancellationToken cancellationToken)
    {
        if (kind == "payment")
        {
            PaymentMethod? method = await payments.GetAsync(id, cancellationToken);
            return method is null
                ? Result.Failure<OrderMethodResponse>(MethodErrors.NotFound(id))
                : OrderMethodMaps.Payment(method, replayed);
        }

        DeliveryMethod? delivery = await deliveries.GetAsync(id, cancellationToken);
        return delivery is null
            ? Result.Failure<OrderMethodResponse>(MethodErrors.NotFound(id))
            : OrderMethodMaps.Delivery(delivery, replayed);
    }
}
