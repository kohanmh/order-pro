using OrderPro.Modules.Ordering.Application.Methods.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Methods;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethods;

internal sealed class GetOrderMethodsQueryHandler(IOrderMethodQueryRepository repository)
    : IQueryHandler<GetOrderMethodsQuery, IReadOnlyList<OrderMethodResponse>>
{
    public async Task<Result<IReadOnlyList<OrderMethodResponse>>> Handle(
        GetOrderMethodsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string kind = (request.Kind ?? string.Empty).Trim().ToLowerInvariant();
        if (kind is not ("payment" or "delivery"))
        {
            return Result.Failure<IReadOnlyList<OrderMethodResponse>>(MethodErrors.KindInvalid);
        }

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        if (kind == "payment")
        {

            IReadOnlyList<PaymentRow> rows = await repository.PaymentListAsync(request.ActiveOnly, search, cancellationToken);
            return rows.Select(row => new OrderMethodResponse(
                row.Id,
                "payment",
                row.Code,
                row.Name,
                row.Description,
                row.SortOrder,
                row.IsDefault,
                row.IsActive,
                row.UsesCustomerCredit,
                row.UsesWallet,
                RowVersionParser.ToBase64(row.RowVersion),
                false)).ToArray();
        }

        IReadOnlyList<DeliveryRow> deliveries = await repository.DeliveryListAsync(request.ActiveOnly, search, cancellationToken);
        return deliveries.Select(row => new OrderMethodResponse(
            row.Id,
            "delivery",
            row.Code,
            row.Name,
            row.Description,
            row.SortOrder,
            row.IsDefault,
            row.IsActive,
            false,
            false,
            RowVersionParser.ToBase64(row.RowVersion),
            false)).ToArray();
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
        byte[] RowVersion);

    internal sealed record DeliveryRow(
        Guid Id,
        string Code,
        string Name,
        string Description,
        int SortOrder,
        bool IsDefault,
        bool IsActive,
        byte[] RowVersion);
}
