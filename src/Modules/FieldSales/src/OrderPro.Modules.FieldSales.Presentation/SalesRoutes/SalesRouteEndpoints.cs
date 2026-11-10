using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Commands.Assign;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Commands.Create;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Commands.Update;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetVisitorSales;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;

namespace OrderPro.Modules.FieldSales.Presentation.SalesRoutes;

internal sealed class GetVisitorSalesRoutes : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/routes", async (
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<IReadOnlyList<VisitorSalesRouteResponse>> result =
                await sender.Send(new GetVisitorSalesRoutesQuery(subjectId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.VisitorAppAccess)
        .Produces<Result<IReadOnlyList<VisitorSalesRouteResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesRoutes);
    }
}

internal sealed class CreateSalesRoute : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/routes", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<FieldSalesResourceResponse> result = await sender.Send(
                new CreateSalesRouteCommand(
                    request.Name,
                    request.Code,
                    request.CityId,
                    request.SalesLineId,
                    request.VerificationPolicyId,
                    request.IsActive),
                cancellationToken);
            return result.Match(
                route => Results.Created($"/fieldsales/admin/routes/{route.Id}", route),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesRoutes);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public int? CityId { get; init; }
        public Guid? SalesLineId { get; init; }
        public Guid? VerificationPolicyId { get; init; }
        public bool IsActive { get; init; } = true;
    }
}

internal sealed class GetSalesRoutes : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/routes", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<SalesRouteListItemResponse>> result =
                await sender.Send(new GetSalesRoutesQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .Produces<Result<IReadOnlyList<SalesRouteListItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesRoutes);
    }
}

internal sealed class UpdateSalesRoute : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("fieldsales/admin/routes/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<SalesRouteResponse> result = await sender.Send(
                new UpdateSalesRouteCommand(
                    id,
                    request.Name,
                    request.Code,
                    request.CityId,
                    request.SalesLineId,
                    request.VerificationPolicyId,
                    request.IsActive,
                    request.RowVersion),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesRoutes);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public int? CityId { get; init; }
        public Guid? SalesLineId { get; init; }
        public Guid? VerificationPolicyId { get; init; }
        public bool IsActive { get; init; } = true;
        public string RowVersion { get; init; } = string.Empty;
    }
}

internal sealed class AssignRouteVerificationPolicy : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("fieldsales/admin/routes/{id:guid}/verification-policy", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<SalesRouteResponse> result = await sender.Send(
                new AssignRouteVerificationPolicyCommand(id, request.VerificationPolicyId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesRoutes);
    }

    internal sealed class Request
    {
        public Guid? VerificationPolicyId { get; init; }
    }
}
