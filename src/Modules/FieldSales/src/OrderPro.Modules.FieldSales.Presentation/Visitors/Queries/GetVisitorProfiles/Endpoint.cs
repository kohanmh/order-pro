using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfiles;

namespace OrderPro.Modules.FieldSales.Presentation.Visitors.GetVisitorProfiles;

internal sealed class Endpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/profiles", async (
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken,
            int page = 1,
            int? pageSize = 10,
            string? searchTerm = null,
            Guid? vendorBranchId = null,
            bool? isActive = null) =>
        {
            Result<PaginatedResult<VisitorProfileListItemResponse>> result =
                await sender.Send(
                    new GetVisitorProfilesQuery(
                        Page: page,
                        PageSize: pageSize ?? 10,
                        SearchTerm: searchTerm ?? string.Empty,
                        AccessToken: CurrentUser.AccessToken(httpContext),
                        VendorBranchId: vendorBranchId,
                        IsActive: isActive),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .Produces<Result<PaginatedResult<VisitorProfileListItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visitors);
    }
}
