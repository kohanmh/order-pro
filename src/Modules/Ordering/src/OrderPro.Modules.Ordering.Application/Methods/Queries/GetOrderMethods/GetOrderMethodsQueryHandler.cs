using OrderPro.Modules.Ordering.Domain.Methods;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethods;

internal sealed class GetOrderMethodsQueryHandler(IDbConnectionFactory dbConnectionFactory)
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
                    m.[RowVersion]
                FROM [ordering].PaymentMethods AS m
                WHERE (@ActiveOnly = 0 OR m.[IsActive] = 1)
                ORDER BY m.[IsDefault] DESC, m.[Id];
                """;

            List<PaymentRow> rows = (await connection.QueryAsync<PaymentRow>(
                new CommandDefinition(sql, new { request.ActiveOnly }, cancellationToken: cancellationToken))).AsList();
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
            new CommandDefinition(deliverySql, new { request.ActiveOnly }, cancellationToken: cancellationToken))).AsList();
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
