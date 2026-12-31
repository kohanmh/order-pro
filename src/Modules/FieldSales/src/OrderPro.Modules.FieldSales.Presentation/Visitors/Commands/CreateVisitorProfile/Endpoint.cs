using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visitors.Commands.Create;

namespace OrderPro.Modules.FieldSales.Presentation.Visitors.CreateVisitorProfile;

internal sealed class Endpoint : IEndpoint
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
                    request.OutSourceId,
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
}
