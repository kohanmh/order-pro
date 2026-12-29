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

internal sealed class GetSalesLines : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/sales-lines", async (
            ISender sender,
            CancellationToken cancellationToken,
            int page = 1,
            int? pageSize = 10,
            string? searchTerm = null,
            Guid? vendorBranchId = null,
            bool? isActive = null) =>
        {
            Result<PaginatedResult<SalesLineResponse>> result =
                await sender.Send(
                    new GetSalesLinesQuery(
                        page,
                        pageSize ?? 10,
                        searchTerm ?? string.Empty,
                        vendorBranchId,
                        isActive),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .Produces<Result<PaginatedResult<SalesLineResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesLines);
    }
}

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

internal sealed class GetSalesLineProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/sales-line-products", async (
            Guid? salesLineId,
            Guid? vendorBranchId,
            string? searchTerm,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<SalesLineProductResponse>> result =
                await sender.Send(
                    new GetSalesLineProductsQuery(
                        salesLineId,
                        vendorBranchId,
                        CurrentUser.AccessToken(httpContext),
                        searchTerm ?? string.Empty),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .Produces<Result<IReadOnlyList<SalesLineProductResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesLines);
    }
}

internal sealed class ReplaceSalesLineProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("fieldsales/admin/sales-lines/{id:guid}/products", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<ReplaceSalesLineProductsResponse> result = await sender.Send(
                new ReplaceSalesLineProductsCommand(id, request.ProductIds),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesLines);
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid> ProductIds { get; init; } = [];
    }
}
