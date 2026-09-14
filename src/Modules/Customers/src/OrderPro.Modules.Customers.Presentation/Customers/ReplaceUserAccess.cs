using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Customers.Commands.ReplaceUserAccess;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class ReplaceUserAccess : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("user-access/{userId:guid}", async (
            Guid userId,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new ReplaceUserAccessCommand(
                userId,
                request.IdempotencyKey,
                request.CustomerIds,
                request.StoreIds);

            Result<UserAccessResponse> result = await sender.Send(command, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }

    internal sealed class Request
    {
        public string IdempotencyKey { get; init; } = string.Empty;
        public IReadOnlyList<Guid>? CustomerIds { get; init; }
        public IReadOnlyList<Guid>? StoreIds { get; init; }
    }
}
