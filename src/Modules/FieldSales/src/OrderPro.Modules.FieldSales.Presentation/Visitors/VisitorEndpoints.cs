using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.EffectiveVendorBranch.Queries;
using OrderPro.Modules.FieldSales.Application.SalesLineScope.Queries.Get;
using OrderPro.Modules.FieldSales.Application.SalesLineScope.Queries.Scope;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visitors.Commands.Create;
using OrderPro.Modules.FieldSales.Application.Visitors.Commands.UpdateVisitor;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorAccess;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfile;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfiles;

namespace OrderPro.Modules.FieldSales.Presentation.Visitors;

internal sealed class GetVisitorProfile : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/profile", async (
            ClaimsPrincipal claims,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<VisitorMeResponse> result =
                await sender.Send(
                    new GetVisitorProfileQuery(subjectId, CurrentUser.AccessToken(httpContext)),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<VisitorMeResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visitors);
    }
}

internal sealed class GetVisitorAccessScope : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/access-scope", async (
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<VisitorAccessScopeResponse> result =
                await sender.Send(new GetVisitorAccessScopeQuery(subjectId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<VisitorAccessScopeResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visitors);
    }
}

internal sealed class GetSalesLineScope : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        // Storefront services use this scope to enforce visitor product and branch restrictions.
        // Empty productIds = unrestricted line (Python parity).
        app.MapGet("fieldsales/sales-line-scope", async (
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<SalesLineScopeResponse> result =
                await sender.Send(new GetSalesLineScopeQuery(subjectId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<SalesLineScopeResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visitors);
    }
}

internal sealed class ValidateSalesLineScope : IEndpoint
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
        .RequireAuthorization()
        .Produces<Result<ValidateSalesLineScopeResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visitors);
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid>? ProductIds { get; init; }
    }
}

internal sealed class GetEffectiveVendorBranch : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/effective-vendor-branch", async (
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<EffectiveVendorBranchResponse> result =
                await sender.Send(new GetEffectiveVendorBranchQuery(subjectId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<EffectiveVendorBranchResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visitors);
    }
}

internal sealed class GetVisitorProfiles : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/profiles", async (
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<VisitorProfileListItemResponse>> result =
                await sender.Send(new GetVisitorProfilesQuery(Bearer(httpContext)), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .Produces<Result<IReadOnlyList<VisitorProfileListItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visitors);
    }

    private static string Bearer(HttpContext httpContext)
    {
        string raw = httpContext.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        return raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? raw[prefix.Length..].Trim()
            : raw.Trim();
    }
}

internal sealed class CreateVisitorProfile : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/admin/profiles", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<VisitorProfileResponse> result = await sender.Send(
                new CreateVisitorProfileCommand(
                    request.UserId,
                    request.Code,
                    request.SupervisorId,
                    request.SalesLineId,
                    request.VendorBranchId,
                    request.IsActive),
                cancellationToken);
            return result.Match(
                profile => Results.Created($"/fieldsales/admin/profiles/{profile.Id}", profile),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visitors);
    }

    internal sealed class Request
    {
        public Guid UserId { get; init; }
        public string Code { get; init; } = string.Empty;
        public Guid? SupervisorId { get; init; }
        public Guid? SalesLineId { get; init; }
        public Guid? VendorBranchId { get; init; }
        public bool IsActive { get; init; } = true;
    }
}

internal sealed class UpdateVisitorProfile : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("fieldsales/admin/profiles/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<VisitorProfileResponse> result = await sender.Send(
                new UpdateVisitorProfileCommand(
                    id,
                    request.UserId,
                    request.Code,
                    request.SupervisorId,
                    request.SalesLineId,
                    request.VendorBranchId,
                    request.IsActive,
                    request.RowVersion),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visitors);
    }

    internal sealed class Request
    {
        public Guid UserId { get; init; }
        public string Code { get; init; } = string.Empty;
        public Guid? SupervisorId { get; init; }
        public Guid? SalesLineId { get; init; }
        public Guid? VendorBranchId { get; init; }
        public bool IsActive { get; init; } = true;
        public string RowVersion { get; init; } = string.Empty;
    }
}
