using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Customer360.Queries.Customers360;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class GetAdminCustomer360 : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/admin/customers/{id:guid}/360", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Customer360> result = await sender.Send(new GetCustomer360Query(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
