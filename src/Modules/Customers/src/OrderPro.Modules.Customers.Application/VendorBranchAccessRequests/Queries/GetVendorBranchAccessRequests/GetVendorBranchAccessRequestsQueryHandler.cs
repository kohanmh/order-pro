using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Domain.ValueObjects;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetVendorBranchAccessRequests;

internal sealed class GetVendorBranchAccessRequestsQueryHandler(
    IVendorBranchAccessRequestsQueryRepository repository,
    IPricingApi pricingApi)
    : IQueryHandler<GetVendorBranchAccessRequestsQuery, PaginatedResult<VendorBranchAccessRequestItem>>
{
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

        (int totalCount, IReadOnlyList<VendorBranchAccessRequestRow> rows) =
            await repository.GetVendorBranchAccessRequestsAsync(
                (int?)request.Status, request.TagCode, storeName, vendorIds, normalizedStoreName.Length >= 4,
                request.Page.HasValue, page, pageSize, cancellationToken);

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
