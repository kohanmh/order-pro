using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.Visits.Commands.CheckIn;

namespace OrderPro.Modules.FieldSales.Presentation.Visits;

internal sealed class CheckInVisit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/visits/check-in", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<VisitCheckInResponse> result = await sender.Send(
                new CheckInVisitCommand(
                    subjectId,
                    request.VisitId,
                    request.Latitude,
                    request.Longitude,
                    request.NfcTagUid,
                    request.NfcSignatureValid,
                    request.QrCode),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.VisitorAppAccess)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }

    internal sealed class Request
    {
        public Guid VisitId { get; init; }
        public decimal? Latitude { get; init; }
        public decimal? Longitude { get; init; }
        public string? NfcTagUid { get; init; }
        public bool? NfcSignatureValid { get; init; }
        public string? QrCode { get; init; }
    }
}
