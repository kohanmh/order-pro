using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.SearchVendorBranches;

internal sealed class SearchVendorBranchesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchVendorBranchesQuery, SearchVendorBranchesResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchVendorBranchesResponse>> Handle(
        SearchVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = VendorBranchSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchVendorBranchesResponse>(VendorBranchErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;
        Guid? vendorId = request.VendorId is null || request.VendorId == Guid.Empty
            ? null
            : request.VendorId;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                b.[Id],
                b.[VendorId],
                b.[Name],
                b.[Code]
            FROM [pricing].VendorBranches AS b
            WHERE b.[IsActive] = 1
              AND (@VendorId IS NULL OR b.[VendorId] = @VendorId)
              AND (
                    @Search IS NULL
                    OR LOWER(b.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(b.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CursorName IS NULL
                    OR b.[Name] > @CursorName
                    OR (
                        b.[Name] = @CursorName
                        AND b.[Id] > @CursorId
                    )
                  )
            ORDER BY
                b.[Name] ASC,
                b.[Id] ASC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        List<BranchRow> items = (await connection.QueryAsync<BranchRow>(
            new CommandDefinition(
                sql,
                new
                {
                    VendorId = vendorId,
                    Search = search,
                    CursorName = request.All ? null : cursor?.Name,
                    CursorId = request.All ? null : cursor?.Id,
                    Take = request.All ? MaxLimit : limit + 1
                },
                cancellationToken: cancellationToken)))
            .AsList();

        if (request.All)
        {
            return new SearchVendorBranchesResponse(
                items.Select(Map).ToList(),
                null,
                false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        BranchRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new VendorBranchSearchCursor(last.Name, last.Id).Encode()
            : null;

        return new SearchVendorBranchesResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchVendorBranchResponse Map(BranchRow row) =>
        new(row.Id, row.VendorId, row.Name, row.Code);

    private sealed record BranchRow(Guid Id, Guid VendorId, string Name, string Code);
}
