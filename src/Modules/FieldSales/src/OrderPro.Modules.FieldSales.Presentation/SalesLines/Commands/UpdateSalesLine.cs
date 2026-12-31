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

internal sealed class UpdateSalesLine : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("fieldsales/admin/sales-lines/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<SalesLineResponse> result = await sender.Send(
                new UpdateSalesLineCommand(
                    id,
                    request.Name,
                    request.Code,
                    request.VendorBranchId,
                    request.OutSourceId,
                    request.IsActive,
                    request.RowVersion),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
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
        public string RowVersion { get; init; } = string.Empty;
    }
}
