using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminReturn;

internal sealed class GetAdminReturnQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminReturnQuery, AdminReturnDetailResponse>
{
    public async Task<Result<AdminReturnDetailResponse>> Handle(
        GetAdminReturnQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string returnSql =
            """
            SELECT
                r.Id,
                r.OrderId,
                r.CustomerId,
                r.Status,
                r.CreatedAtUtc
            FROM [ordering].ReturnRequests AS r
            WHERE r.Id = @ReturnId;
            """;

        ReturnRow? value = await connection.QuerySingleOrDefaultAsync<ReturnRow>(new CommandDefinition(
            returnSql,
            new { request.ReturnId }, cancellationToken: cancellationToken));
        if (value is null)
        {
            return Result.Failure<AdminReturnDetailResponse>(ReturnErrors.NotFound(request.ReturnId));
        }

        const string lineSql =
            """
            SELECT
                l.Id,
                l.OrderLineId,
                l.Quantity,
                l.ProductNameSnapshot,
                l.ProductSkuSnapshot,
                l.UnitPriceMinorUnits,
                l.Reason
            FROM [ordering].ReturnLines AS l
            WHERE l.ReturnId = @ReturnId
            ORDER BY l.Id;
            """;

        List<AdminReturnLineResponse> lines = (await connection.QueryAsync<AdminReturnLineResponse>(new CommandDefinition(
            lineSql,
            new { request.ReturnId }, cancellationToken: cancellationToken))).AsList();

        return new AdminReturnDetailResponse(
            value.Id,
            value.OrderId,
            value.CustomerId,
            OrderingStatusDisplay.ReturnRequest(value.Status),
            value.CreatedAtUtc,
            lines);
    }

    private sealed record ReturnRow(
        Guid Id,
        Guid OrderId,
        Guid CustomerId,
        string Status,
        DateTime CreatedAtUtc);
}
