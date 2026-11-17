using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Commands.Assign;

namespace OrderPro.Modules.FieldSales.Presentation.SalesRoutes;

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
