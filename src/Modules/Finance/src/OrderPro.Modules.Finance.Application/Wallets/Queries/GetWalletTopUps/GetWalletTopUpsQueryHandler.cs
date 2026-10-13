using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUps;

internal sealed class GetWalletTopUpsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetWalletTopUpsQuery, PaginatedResult<WalletTopUpResponse>>
{
    public async Task<Result<PaginatedResult<WalletTopUpResponse>>> Handle(
        GetWalletTopUpsQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize switch
        {
            < 1 => 10,
            > 100 => 100,
            _ => request.PageSize
        };
        string? status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim();

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [finance].WalletTopUpRequests
            WHERE (@Status IS NULL OR Status = @Status)
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) {baseSql};",
            new { Status = status });

        string dataSql =
            $"""
            SELECT
                Id, CustomerId, AmountMinorUnits, ReferenceNumber, ReceiptObjectKey, Status,
                ReviewedBy, ReviewedAtUtc, ReviewNote, RowVersion
            {baseSql}
            ORDER BY CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<Row> rows = (await connection.QueryAsync<Row>(
            dataSql,
            new
            {
                Status = status,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            })).AsList();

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

        return new PaginatedResult<WalletTopUpResponse>(mapped, page, pageSize, totalCount);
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
