using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.Verification;
using OrderPro.Modules.FieldSales.Application.VerificationPolicy.Commands.Create;
using OrderPro.Modules.FieldSales.Application.VerificationPolicy.Commands.Update;
using OrderPro.Modules.FieldSales.Application.VerificationPolicy.Queries.GetVerificationPolicies;

namespace OrderPro.Modules.FieldSales.Presentation.Policies;

internal sealed class GetVerificationPolicies : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/policies", async (
            ISender sender,
            CancellationToken cancellationToken,
            string? searchTerm = null,
            bool? isDefault = null,
            string? mode = null) =>
        {
            Result<IReadOnlyList<VisitVerificationPolicyResponse>> result =
                await sender.Send(
                    new GetVerificationPoliciesQuery(
                        searchTerm ?? string.Empty,
                        isDefault,
                        mode),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .Produces<Result<IReadOnlyList<VisitVerificationPolicyResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Policies);
    }
}

internal sealed class CreateVerificationPolicy : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/admin/policies", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<VisitVerificationPolicyResponse> result = await sender.Send(
                new CreateVerificationPolicyCommand(
                    request.Name,
                    request.GpsEnabled,
                    request.GpsMaxDistanceMeters,
                    request.NfcEnabled,
                    request.QrEnabled,
                    request.Mode,
                    request.AllowSupervisorOverride,
                    request.IsDefault),
                cancellationToken);
            return result.Match(
                policy => Results.Created($"/fieldsales/admin/policies/{policy.Id}", policy),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Policies);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public bool GpsEnabled { get; init; }
        public int GpsMaxDistanceMeters { get; init; }
        public bool NfcEnabled { get; init; }
        public bool QrEnabled { get; init; }
        public string Mode { get; init; } = string.Empty;
        public bool AllowSupervisorOverride { get; init; }
        public bool IsDefault { get; init; }
    }
}

internal sealed class UpdateVerificationPolicy : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("fieldsales/admin/policies/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<VisitVerificationPolicyResponse> result = await sender.Send(
                new UpdateVerificationPolicyCommand(
                    id,
                    request.Name,
                    request.GpsEnabled,
                    request.GpsMaxDistanceMeters,
                    request.NfcEnabled,
                    request.QrEnabled,
                    request.Mode,
                    request.AllowSupervisorOverride,
                    request.IsDefault,
                    request.RowVersion),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Policies);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public bool GpsEnabled { get; init; }
        public int GpsMaxDistanceMeters { get; init; }
        public bool NfcEnabled { get; init; }
        public bool QrEnabled { get; init; }
        public string Mode { get; init; } = string.Empty;
        public bool AllowSupervisorOverride { get; init; }
        public bool IsDefault { get; init; }
        public string RowVersion { get; init; } = string.Empty;
    }
}
