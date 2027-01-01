using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.Verification;
using OrderPro.Modules.FieldSales.Application.VerificationPolicy.Commands.Create;
using OrderPro.Modules.FieldSales.Application.VerificationPolicy.Commands.Update;
using OrderPro.Modules.FieldSales.Application.VerificationPolicy.Queries.GetVerificationPolicies;

namespace OrderPro.Modules.FieldSales.Presentation.Policies;

internal sealed class GetVerificationPolicies : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/policies", async (
            ISender sender,
            CancellationToken cancellationToken,
            string? searchTerm = null, bool? isDefault = null, string? mode = null) =>
        {
            Result<IReadOnlyList<VisitVerificationPolicyResponse>> result =
                await sender.Send(new GetVerificationPoliciesQuery(searchTerm ?? string.Empty, isDefault, mode), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .Produces<Result<IReadOnlyList<VisitVerificationPolicyResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Policies);
    }
}
