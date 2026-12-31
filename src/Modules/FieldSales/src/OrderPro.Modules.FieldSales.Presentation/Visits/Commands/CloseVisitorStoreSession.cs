using OrderPro.Modules.FieldSales.Application.Visits.Commands.StoreSessions;
using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;

namespace OrderPro.Modules.FieldSales.Presentation.Visits;

internal sealed class CloseVisitorStoreSession : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("fieldsales/store-session", async (
            HttpRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            string handle = request.Headers[VisitorStoreSessionContract.HeaderName].ToString().Trim();
            await sender.Send(new CloseStoreSessionCommand(handle), cancellationToken);

            return Results.NoContent();
        })
        .RequireAuthorization(Permissions.VisitorAppAccess)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }
}
