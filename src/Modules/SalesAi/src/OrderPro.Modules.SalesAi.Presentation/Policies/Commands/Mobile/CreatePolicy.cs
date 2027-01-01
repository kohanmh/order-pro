using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Policies.Commands.CreateSalesPolicy;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class CreatePolicy : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("sales-ai/policies", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new CreateSalesPolicyCommand(request.Name, request.RuleJson), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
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
