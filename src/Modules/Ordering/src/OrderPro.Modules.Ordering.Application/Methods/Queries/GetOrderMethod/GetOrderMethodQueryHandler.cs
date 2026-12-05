using OrderPro.Modules.Ordering.Domain.Methods;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethod;

internal sealed class GetOrderMethodQueryHandler(IDbConnectionFactory dbConnectionFactory)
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        if (kind == "payment")
        {
            const string sql =
                """
                SELECT
                    m.[Id],
                    m.[Code],
                    m.[Name],
                    m.[Description],
                    m.[SortOrder],
                    m.[IsDefault],
                    m.[IsActive],
                    m.[UsesCustomerCredit],
                    m.[UsesWallet],
                    m.[CreatedAtUtc],
                    m.[UpdatedAtUtc],
                    m.[RowVersion]
                FROM [ordering].PaymentMethods AS m
                WHERE m.[Id] = @Id;
                """;

            PaymentRow? payment = await connection.QuerySingleOrDefaultAsync<PaymentRow>(
                new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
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

        const string deliverySql =
            """
            SELECT
                m.[Id],
                m.[Code],
                m.[Name],
                m.[Description],
                m.[SortOrder],
                m.[IsDefault],
                m.[IsActive],
                m.[CreatedAtUtc],
                m.[UpdatedAtUtc],
                m.[RowVersion]
            FROM [ordering].DeliveryMethods AS m
            WHERE m.Id = @Id;
            """;

        DeliveryRow? delivery = await connection.QuerySingleOrDefaultAsync<DeliveryRow>(
            new CommandDefinition(deliverySql, new { request.Id }, cancellationToken: cancellationToken));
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
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        byte[] RowVersion);

    private sealed record DeliveryRow(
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
