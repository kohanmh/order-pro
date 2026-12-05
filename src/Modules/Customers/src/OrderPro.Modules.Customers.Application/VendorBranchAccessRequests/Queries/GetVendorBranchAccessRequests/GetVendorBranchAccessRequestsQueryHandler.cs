using System.ComponentModel;
using System.Data.Common;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Domain.ValueObjects;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetVendorBranchAccessRequests;

internal sealed class GetVendorBranchAccessRequestsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingApi pricingApi)
    : IQueryHandler<GetVendorBranchAccessRequestsQuery, PaginatedResult<VendorBranchAccessRequestItem>>
{
    private static readonly (string Source, string Target) SearchCharacterTranslations =
        PersianSearchText.GetCharacterTranslations();

    private static readonly Dictionary<VendorBranchAccessRequestStatus, string> StatusDescriptions =
        Enum.GetValues<VendorBranchAccessRequestStatus>().ToDictionary(
            status => status,
            status => typeof(VendorBranchAccessRequestStatus).GetField(status.ToString())?
                .GetCustomAttribute<DescriptionAttribute>()?.Description ?? "نامشخص");

    public async Task<Result<PaginatedResult<VendorBranchAccessRequestItem>>> Handle(
        GetVendorBranchAccessRequestsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.Status is { } status && !Enum.IsDefined(status))
        {
            return Result.Failure<PaginatedResult<VendorBranchAccessRequestItem>>(
                VendorBranchAccessRequestErrors.InvalidStatus);
        }

        (int page, int pageSize, string storeName) = PagingNormalizer.Normalize(
            request.Page ?? 1, request.PageSize, request.StoreName);
        string normalizedStoreName = PersianSearchText.NormalizeCollapsed(storeName);
        if (normalizedStoreName.Length == 1)
        {
            return new PaginatedResult<VendorBranchAccessRequestItem>([], page, pageSize, 0);
        }

        string vendorCode = PersianSearchText.NormalizeCollapsed(request.VendorCode);
        IReadOnlyList<VendorLookup> vendors = await pricingApi.GetVendorsAsync(cancellationToken);
        var vendorById = vendors.ToDictionary(vendor => vendor.Id);
        string? vendorIds = null;
        if (!string.IsNullOrEmpty(vendorCode))
        {
            Guid[] matches = [.. vendors
                .Where(vendor => string.Equals(
                    PersianSearchText.NormalizeCollapsed(vendor.Code), vendorCode, StringComparison.Ordinal))
                .Select(vendor => vendor.Id)];
            if (matches.Length == 0)
            {
                return new PaginatedResult<VendorBranchAccessRequestItem>([], page, pageSize, 0);
            }

            vendorIds = JsonSerializer.Serialize(matches);
        }

        const string fromSql =
            """
            FROM [customers].[VendorBranchAccessRequests] AS r
            INNER JOIN [customers].[Stores] AS s ON s.Id = r.StoreId
            INNER JOIN [customers].[Customers] AS c ON c.Id = r.CustomerId
            CROSS APPLY (VALUES (
                LOWER(REPLACE(TRANSLATE(s.Name, @SearchSource, @SearchTarget), N' ', N'')),
                LOWER(REPLACE(TRANSLATE(s.TagCode, @SearchSource, @SearchTarget), N' ', N''))
            )) AS search (StoreName, TagCode)
            WHERE (@Status IS NULL OR r.Status = @Status)
              AND (@TagCode = N'' OR search.TagCode = @TagCode)
              AND (@StoreName = N''
                  OR search.StoreName LIKE @StoreName + N'%'
                  OR (@UseContains = 1 AND search.StoreName LIKE N'%' + @StoreName + N'%'))
              AND (@VendorIds IS NULL OR r.VendorId IN (
                  SELECT Id FROM OPENJSON(@VendorIds) WITH (Id uniqueidentifier '$')
              ))
            """;

        var parameters = new
        {
            Status = (int?)request.Status,
            TagCode = PersianSearchText.NormalizeCollapsed(request.TagCode),
            StoreName = normalizedStoreName,
            VendorIds = vendorIds,
            UseContains = normalizedStoreName.Length >= 4 ? 1 : 0,
            SearchSource = SearchCharacterTranslations.Source,
            SearchTarget = SearchCharacterTranslations.Target,
            Offset = (page - 1L) * pageSize,
            PageSize = pageSize
        };

        const string dataSql =
            $"""
            SELECT r.Id, s.Name AS StoreName, c.Name AS CustomerName,
                   r.VendorId, s.TagCode, r.Status, r.RequestedAtUtc
            {fromSql}
            ORDER BY r.RequestedAtUtc DESC, r.Id DESC
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int totalCount;
        List<VendorBranchAccessRequestRow> rows;
        if (request.Page.HasValue)
        {
            const string sql = $"SELECT COUNT(*) {fromSql};{dataSql} OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;";
            using SqlMapper.GridReader results = await connection.QueryMultipleAsync(
                new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));
            totalCount = await results.ReadSingleAsync<int>();
            rows = (await results.ReadAsync<VendorBranchAccessRequestRow>()).AsList();
        }
        else
        {
            rows = (await connection.QueryAsync<VendorBranchAccessRequestRow>(
                new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();
            totalCount = rows.Count;
        }

        var items = new List<VendorBranchAccessRequestItem>(rows.Count);
        foreach (VendorBranchAccessRequestRow row in rows)
        {
            VendorLookup? vendor = vendorById.GetValueOrDefault(row.VendorId);
            items.Add(new VendorBranchAccessRequestItem(
                row.Id, row.StoreName, row.CustomerName, vendor?.Name, vendor?.Code, row.TagCode,
                StatusDescriptions.GetValueOrDefault(row.Status, "نامشخص"),
                PersianDate.FromUtcDateTime(row.RequestedAtUtc)));
        }

        return new PaginatedResult<VendorBranchAccessRequestItem>(
            items, page, request.Page.HasValue ? pageSize : totalCount, totalCount);
    }

}
