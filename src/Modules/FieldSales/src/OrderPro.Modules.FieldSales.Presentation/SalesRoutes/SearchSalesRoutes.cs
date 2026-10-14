using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.SearchSalesRoutes;

namespace OrderPro.Modules.FieldSales.Presentation.SalesRoutes;

internal sealed class SearchSalesRoutes : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/routes/search", async (
            [AsParameters] Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new SearchSalesRoutesQuery(
                request.Q ?? "",
                request.All,
                request.Limit ?? 20,
                request.Cursor);
            Result<SearchSalesRoutesResponse> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .Produces<Result<SearchSalesRoutesResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesRoutes);
    }

    internal sealed record Request(
        string? Q = null,
        bool All = false,
        int? Limit = null,
        string? Cursor = null);
}
