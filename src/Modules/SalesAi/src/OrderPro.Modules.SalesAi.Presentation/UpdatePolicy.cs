using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Policies;
using OrderPro.Modules.SalesAi.Application.Policies.Commands.UpdatePolicy;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class UpdatePolicy : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("sales-ai/policies/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new UpdatePolicyCommand(id, request.Name, request.RuleJson, new SalesPolicyFields { RuleJson = request.RuleJson }),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Write)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string? RuleJson { get; init; }
    }
}
