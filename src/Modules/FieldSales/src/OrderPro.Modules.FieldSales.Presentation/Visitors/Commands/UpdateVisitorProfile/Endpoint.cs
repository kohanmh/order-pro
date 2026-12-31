using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visitors.Commands.UpdateVisitor;

namespace OrderPro.Modules.FieldSales.Presentation.Visitors.UpdateVisitorProfile;

internal sealed class Endpoint : IEndpoint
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
                    request.OutSourceId,
                    request.IsActive,
                    request.RowVersion),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visitors);
    }
}
