using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;

namespace OrderPro.Modules.FieldSales.Presentation.SalesRoutes;

internal sealed class GetSalesRoutes : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/routes", async (
            ISender sender,
            CancellationToken cancellationToken,
            int page = 1,
            int? pageSize = 10,
            string? searchTerm = null,
            Guid? salesLineId = null,
            Guid? verificationPolicyId = null,
            bool? isActive = null) =>
        {
            Result<PaginatedResult<SalesRouteListItemResponse>> result =
                await sender.Send(
                    new GetSalesRoutesQuery(
                        Page: page,
                        PageSize: pageSize ?? 10,
                        SearchTerm: searchTerm ?? string.Empty,
                        SalesLineId: salesLineId,
                        VerificationPolicyId: verificationPolicyId,
                        IsActive: isActive),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .Produces<Result<PaginatedResult<SalesRouteListItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesRoutes);
    }
}
