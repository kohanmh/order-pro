using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendors;

internal sealed class GetStoreVendorsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingClient pricingClient)
    : IQueryHandler<GetStoreVendorsQuery, PaginatedResult<StoreVendorResponse>>
{
    public async Task<Result<PaginatedResult<StoreVendorResponse>>> Handle(
        GetStoreVendorsQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize < 1 ? 10 : request.PageSize;

        string term = (request.SearchTerm ?? string.Empty).Trim();
        if (term.Length > 100)
        {
            term = term[..100];
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string baseSql =
            """
            FROM [customers].[StoreVendorBranches] AS svb
            INNER JOIN [customers].[Stores] AS s
                ON s.[Id] = svb.[StoreId]
            WHERE (@StoreId IS NULL OR svb.[StoreId] = @StoreId)
              AND (@VendorId IS NULL OR svb.[VendorId] = @VendorId)
              AND (
                    @Search IS NULL
                    OR @Search = N''
                    OR LOWER(s.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            """;

        var filter = new
        {
            request.StoreId,
            request.VendorId,
            Search = term
        };

        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, filter, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                svb.[Id]             AS Id,
                svb.[StoreId]        AS StoreId,
                s.[Name]             AS StoreName,
                svb.[VendorId]       AS VendorId,
                svb.[VendorBranchId] AS VendorBranchId
            {baseSql}
            ORDER BY svb.[Id] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            request.StoreId,
            request.VendorId,
            Search = term,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<StoreVendorRaw> rows = (await connection.QueryAsync<StoreVendorRaw>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken)))
            .AsList();

        // ─── اگه صفحه خالی بود، برگردون ───
        if (rows.Count == 0)
        {
            return Result.Success(new PaginatedResult<StoreVendorResponse>(
                [], page, pageSize, totalCount));
        }

        Guid[] vendorIds = [.. rows.Select(r => r.VendorId).Distinct()];

        IReadOnlyList<VendorResponse> vendors =
            await pricingClient.GetVendorsAsync(vendorIds, cancellationToken);

        var vendorBranches = vendors
            .GroupBy(v => v.VendorId)
            .ToDictionary(
                g => g.Key,
                g => g.ToDictionary(x => x.BranchId, x => x.BranchName));

        var items = rows
            .Select(r => new StoreVendorResponse(
                r.Id,
                r.StoreId,
                r.StoreName,
                r.VendorId,
                GetVendorName(vendors, r.VendorId),
                r.VendorBranchId,
                GetBranchName(vendorBranches, r.VendorId, r.VendorBranchId)))
            .ToList();

        return Result.Success(new PaginatedResult<StoreVendorResponse>(
            items, page, pageSize, totalCount));
    }

    private static string GetVendorName(IReadOnlyList<VendorResponse> vendors, Guid vendorId)
        => vendors.FirstOrDefault(v => v.VendorId == vendorId)?.VendorName ?? "Unknown";

    private static string GetBranchName(
        Dictionary<Guid, Dictionary<Guid, string>> vendorBranches,
        Guid vendorId,
        Guid branchId)
    {
        if (vendorBranches.TryGetValue(vendorId, out Dictionary<Guid, string>? branches)
            && branches.TryGetValue(branchId, out string? name))
        {
            return name;
        }
        return "Unknown";
    }

    private sealed record StoreVendorRaw(
        Guid Id,
        Guid StoreId,
        string StoreName,
        Guid VendorId,
        Guid VendorBranchId);
}