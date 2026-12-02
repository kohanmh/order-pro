using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Files;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetVendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.Presentation.VendorBranchAccessRequests;

internal sealed class ExportVendorBranchAccessRequests : IEndpoint
{
    internal static IReadOnlyList<(string Header, Func<VendorBranchAccessRequestItem, string?> Value)> Columns { get; } =
    [
        ("Request ID", item => item.Id.ToString("D")),
        ("Store", item => item.StoreName),
        ("Customer", item => item.CustomerName),
        ("Vendor", item => item.VendorName),
        ("Vendor Code", item => item.VendorCode),
        ("Store Tag Code", item => item.TagCode),
        ("Status", item => item.Status),
        ("Requested At (Jalali, Local Time)", item => item.RequestedAtUtc)
    ];

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(GetVendorBranchAccessRequest.Route + "/export", async (
            [AsParameters] VendorBranchAccessRequestFilters filters,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<VendorBranchAccessRequestItem>> result = await sender.Send(
                new GetVendorBranchAccessRequestsQuery(
                    null, 10, filters.Status, filters.TagCode, filters.VendorCode, filters.StoreName),
                cancellationToken);
            return result.Match(
                page => Results.File(
                    ExcelWorkbook.Write(page.Items, Columns, "Access Requests", cancellationToken),
                    ExcelWorkbook.ContentType,
                    "vendor-branch-access-requests.xlsx"),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Export)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }
}
