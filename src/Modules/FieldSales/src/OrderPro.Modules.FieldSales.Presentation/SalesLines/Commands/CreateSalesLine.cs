using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Commands.Create;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Commands.Replace;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Commands.Update;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Queries;
using OrderPro.Modules.FieldSales.Application.SalesLines;

namespace OrderPro.Modules.FieldSales.Presentation.SalesLines;

internal sealed class CreateSalesLine : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/admin/sales-lines", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<SalesLineResponse> result = await sender.Send(
                new CreateSalesLineCommand(
                    request.Name,
                    request.Code,
                    request.VendorBranchId,
                    request.OutSourceId,
                    request.IsActive),
                cancellationToken);
            return result.Match(
                line => Results.Created($"/fieldsales/admin/sales-lines/{line.Id}", line),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesLines);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public Guid? VendorBranchId { get; init; }
        public decimal? OutSourceId { get; init; }
        public bool IsActive { get; init; } = true;
    }
}
