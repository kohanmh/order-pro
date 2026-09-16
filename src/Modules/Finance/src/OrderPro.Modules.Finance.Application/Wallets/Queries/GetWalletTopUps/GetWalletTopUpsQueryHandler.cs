using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Domain.Wallets;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUps;

internal sealed class GetWalletTopUpsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetWalletTopUpsQuery, IReadOnlyList<WalletTopUpResponse>>
{
    public async Task<Result<IReadOnlyList<WalletTopUpResponse>>> Handle(
        GetWalletTopUpsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        string? status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim();
        const string sql =
            """
            SELECT TOP (500)
                Id, CustomerId, AmountMinorUnits, ReferenceNumber, ReceiptObjectKey, Status,
                ReviewedBy, ReviewedAtUtc, ReviewNote, RowVersion
            FROM [finance].WalletTopUpRequests
            WHERE (@Status IS NULL OR Status = @Status)
            ORDER BY CreatedAtUtc DESC
            """;
        List<Row> rows = (await connection.QueryAsync<Row>(sql, new { Status = status })).AsList();
        var mapped = rows
            .Select(x => new WalletTopUpResponse(
                x.Id,
                x.CustomerId,
                x.AmountMinorUnits,
                x.ReferenceNumber,
                x.ReceiptObjectKey,
                x.Status,
                x.ReviewedBy,
                x.ReviewedAtUtc,
                x.ReviewNote,
                Convert.ToBase64String(x.RowVersion),
                false))
            .ToList();
        return mapped;
    }

    private sealed record Row(
        Guid Id,
        Guid CustomerId,
        long AmountMinorUnits,
        string ReferenceNumber,
        string? ReceiptObjectKey,
        string Status,
        Guid? ReviewedBy,
        DateTime? ReviewedAtUtc,
        string ReviewNote,
        byte[] RowVersion);
}
