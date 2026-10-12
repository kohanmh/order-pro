using System.Text;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Export.Queries.ExportCustomersMasterData;
using OrderPro.Modules.Customers.Presentation;

namespace OrderPro.Modules.Customers.Presentation.Export;

internal sealed class ExportCustomersMasterData : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customers/admin/export/{resource}", async (
            string resource,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<CustomersExportResponse> result =
                await sender.Send(new ExportCustomersMasterDataQuery(resource), cancellationToken);

            return result.Match(
                value => Results.File(
                    Encoding.UTF8.GetBytes(value.Content),
                    "text/csv",
                    $"{value.Resource}.csv"),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Export)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }
}
