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
