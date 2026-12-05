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
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);
        string? status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim();

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [finance].WalletTopUpRequests
            WHERE (@Status IS NULL OR Status = @Status)
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            new { Status = status }, cancellationToken: cancellationToken));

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

        List<Row> rows = (await connection.QueryAsync<Row>(new CommandDefinition(
            dataSql,
            new
            {
                Status = status,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            }, cancellationToken: cancellationToken))).AsList();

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
