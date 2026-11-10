using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.FieldSales.Application.SalesLineScope.Queries.Scope;
using OrderPro.Modules.FieldSales.Application.Visitors;

namespace OrderPro.Modules.FieldSales.Presentation.Visitors.ValidateSalesLineScope;

internal sealed class Endpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/sales-line-scope/validate", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<ValidateSalesLineScopeResponse> result = await sender.Send(
                new ValidateSalesLineScopeQuery(subjectId, request.ProductIds ?? []),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.VisitorAppAccess)
        .Produces<Result<ValidateSalesLineScopeResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visitors);
    }
}
