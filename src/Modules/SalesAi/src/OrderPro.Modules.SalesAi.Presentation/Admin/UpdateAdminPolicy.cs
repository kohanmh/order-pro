using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Policies;
using OrderPro.Modules.SalesAi.Application.Policies.Commands.UpdatePolicy;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class UpdateAdminPolicy : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("intelligence/admin/sales-ai/policies/{id:guid}", async (
            Guid id,
            AdminPolicyRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            SalesPolicyFields fields = request.ToFields();
            Result result = await sender.Send(
                new UpdatePolicyCommand(id, request.Name, fields.RuleJson, fields),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Write)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }
}
