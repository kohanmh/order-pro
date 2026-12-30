using OrderPro.Modules.Customers.Domain.Stores;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Pricing;
using OrderPro.Modules.Customers.Application.Stores.Queries;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranches;

internal sealed class GetStoreVendorBranchesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingClient pricingClient)
    : IQueryHandler<GetStoreVendorBranchesQuery, IReadOnlyList<StoreVendorBranchResponse>>
{
    public async Task<Result<IReadOnlyList<StoreVendorBranchResponse>>> Handle(
        GetStoreVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string existsSql = "SELECT CASE WHEN EXISTS (SELECT 1 FROM [customers].Stores WHERE Id = @StoreId) THEN 1 ELSE 0 END;";
        bool exists = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(existsSql, new { request.StoreId }, cancellationToken: cancellationToken));
        if (!exists)
        {
            return Result.Failure<IReadOnlyList<StoreVendorBranchResponse>>(StoreErrors.NotFound(request.StoreId));
        }

        const string sql =
            """
            SELECT b.Id, b.StoreId, b.VendorId, b.VendorBranchId,
                   c.OutSourceCompanyID AS OwnerCompanyId, c.OutSourceStatusID AS OwnerStatus,
                   c.NationalCode, s.TagCode, s.PostalCode
            FROM [customers].StoreVendorBranches AS b
            LEFT JOIN [customers].Stores AS s ON s.Id = b.StoreId
            LEFT JOIN [customers].Customers AS c ON c.Id = s.CustomerId AND c.IsDeleted = 0
            WHERE b.StoreId = @StoreId
            ORDER BY b.VendorId;
            """;

        List<StoreBranchStatusRow> rows =
            (await connection.QueryAsync<StoreBranchStatusRow>(new CommandDefinition(sql, new { request.StoreId }, cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, VendorBranchLookup> names = await StoreVendorBranchNameComposer.LoadAsync(
            pricingClient,
            rows.Select(item => item.VendorBranchId),
            cancellationToken);

        var ambiguousCodes = names.Values
            .GroupBy(branch => StoreBranchStatusRow.CompanyCode(branch.Code))
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet();

        Dictionary<int, string?> statuses = [];
        if (rows.Count > 0)
        {
            StoreBranchStatusRow source = rows[0];
            string[] nationalCodes = source.NationalCodeVariants();
            int[] companies = [.. names.Values
                .Select(branch => StoreBranchStatusRow.CompanyCode(branch.Code))
                .OfType<int>()
                .Where(code => code != source.OwnerCompanyId && !ambiguousCodes.Contains(code))];

            if (companies.Length > 0 && nationalCodes.Length > 0 &&
                !string.IsNullOrWhiteSpace(source.TagCode) && !string.IsNullOrWhiteSpace(source.PostalCode))
            {
                const string candidatesSql =
                    """
                    SELECT c.OutSourceCompanyID AS CompanyId, c.OutSourceStatusID AS StatusId
                    FROM [customers].Customers AS c
                    INNER JOIN [customers].Stores AS s ON s.CustomerId = c.Id
                    WHERE c.IsDeleted = 0 AND c.OutSourceCompanyID IN @Companies
                      AND c.NationalCode IN @NationalCodes
                      AND s.TagCode = @TagCode AND s.PostalCode = @PostalCode;
                    """;
                IEnumerable<BranchCustomerStatus> matches = await connection.QueryAsync<BranchCustomerStatus>(
                    new CommandDefinition(candidatesSql, new
                    {
                        Companies = companies,
                        NationalCodes = nationalCodes,
                        source.TagCode,
                        source.PostalCode
                    }, cancellationToken: cancellationToken));
                statuses = StoreBranchStatusRow.UniqueStatuses(matches);
            }
        }

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        StoreVendorBranchResponse[] items =
        [
            .. rows.Select(item =>
            {
                (string vendorName, string vendorBranchName, string vendorBranchCode) =
                    StoreVendorBranchNameComposer.Names(names, item.VendorBranchId);
                return new StoreVendorBranchResponse(
                    item.Id,
                    item.StoreId,
                    item.VendorId,
                    item.VendorBranchId,
                    vendorName,
                    vendorBranchName,
                    vendorBranchCode,
                    item.Resolve(names.GetValueOrDefault(item.VendorBranchId), ambiguousCodes, statuses));
            })
        ];

        if (term.Length == 0)
        {
            return items;
        }

        return items
            .Where(item =>
                item.VendorName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.VendorBranchName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.VendorBranchCode.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.VendorId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.VendorBranchId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }
}
