using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Policies;
using OrderPro.Modules.SalesAi.Application.Policies.Commands.CreateSalesPolicy;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class CreateAdminPolicy : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/sales-ai/policies", async (
            AdminPolicyRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            SalesPolicyFields fields = request.ToFields();
            Result<Guid> result = await sender.Send(
                new CreateSalesPolicyCommand(request.Name, fields.RuleJson, fields),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Write)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }
}
