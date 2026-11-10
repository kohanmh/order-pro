using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Proofs;
using OrderPro.Modules.Ordering.Application.Proofs.Commands.UploadProofOfDelivery;

namespace OrderPro.Modules.Ordering.Presentation.Proofs;

internal sealed class UploadProofOfDelivery : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("orders/proof-of-delivery/upload", async (
            IFormFile file,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            await using Stream stream = file.OpenReadStream();
            using var content = new MemoryStream();
            await stream.CopyToAsync(content, cancellationToken);
            Result<ProofUploadResponse> result = await sender.Send(
                new UploadProofOfDeliveryCommand(content.ToArray(), file.ContentType, file.Length),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.DriverRoutes)
        .DisableAntiforgery()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Proofs);
    }
}
