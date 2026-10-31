using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Domain.Methods;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethods;

internal sealed class GetOrderMethodsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingQuoteClient pricing)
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        if (kind == "payment")
        {
            const string sql =
                """
                SELECT
                    m.Id,
                    m.Code,
                    m.Name,
                    m.Description,
                    m.SortOrder,
                    m.IsDefault,
                    m.IsActive,
                    m.UsesCustomerCredit,
                    m.UsesWallet,
                    m.RowVersion
                FROM [ordering].PaymentMethods AS m
                WHERE (@ActiveOnly = 0 OR m.IsActive = 1)
                ORDER BY m.IsDefault DESC, m.SortOrder, m.Id;
                """;

            List<PaymentRow> rows = (await connection.QueryAsync<PaymentRow>(
                sql,
                new { request.ActiveOnly })).AsList();
            Result<IReadOnlySet<Guid>?> paymentFilter = await VendorMethodFilterAsync(
                request,
                payment: true,
                cancellationToken);
            if (paymentFilter.IsFailure)
            {
                return Result.Failure<IReadOnlyList<OrderMethodResponse>>(paymentFilter.Error);
            }

            if (paymentFilter.Value is IReadOnlySet<Guid> allowedPayments)
            {
                rows = rows.Where(row => allowedPayments.Contains(row.Id)).ToList();
            }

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

        const string deliverySql =
            """
            SELECT
                m.Id,
                m.Code,
                m.Name,
                m.Description,
                m.SortOrder,
                m.IsDefault,
                m.IsActive,
                m.RowVersion
            FROM [ordering].DeliveryMethods AS m
            WHERE (@ActiveOnly = 0 OR m.IsActive = 1)
            ORDER BY m.IsDefault DESC, m.SortOrder, m.Id;
            """;

        List<DeliveryRow> deliveries = (await connection.QueryAsync<DeliveryRow>(
            deliverySql,
            new { request.ActiveOnly })).AsList();
        Result<IReadOnlySet<Guid>?> deliveryFilter = await VendorMethodFilterAsync(
            request,
            payment: false,
            cancellationToken);
        if (deliveryFilter.IsFailure)
        {
            return Result.Failure<IReadOnlyList<OrderMethodResponse>>(deliveryFilter.Error);
        }

        if (deliveryFilter.Value is IReadOnlySet<Guid> allowedDeliveries)
        {
            deliveries = deliveries.Where(row => allowedDeliveries.Contains(row.Id)).ToList();
        }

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

    private async Task<Result<IReadOnlySet<Guid>?>> VendorMethodFilterAsync(
        GetOrderMethodsQuery request,
        bool payment,
        CancellationToken cancellationToken)
    {
        if (request.VendorBranchId is not Guid vendorBranchId || vendorBranchId == Guid.Empty)
        {
            return Result.Success<IReadOnlySet<Guid>?>(null);
        }

        Result<VendorBranchMethodRestrictions> restrictions = await pricing.GetMethodRestrictionsAsync(
            vendorBranchId,
            request.BearerToken,
            cancellationToken);
        if (restrictions.IsFailure)
        {
            return Result.Failure<IReadOnlySet<Guid>?>(restrictions.Error);
        }

        IReadOnlyList<Guid>? ids = payment
            ? restrictions.Value.PaymentMethodIds
            : restrictions.Value.DeliveryMethodIds;
        return Result.Success<IReadOnlySet<Guid>?>(ids?.ToHashSet());
    }

    private sealed record PaymentRow(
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

    private sealed record DeliveryRow(
        Guid Id,
        string Code,
        string Name,
        string Description,
        int SortOrder,
        bool IsDefault,
        bool IsActive,
        byte[] RowVersion);
}
