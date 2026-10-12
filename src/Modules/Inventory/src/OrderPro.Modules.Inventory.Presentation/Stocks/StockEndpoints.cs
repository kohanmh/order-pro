using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Intelligence.Queries.GetIntelligenceStocks;
using OrderPro.Modules.Inventory.Application.Stocks;
using OrderPro.Modules.Inventory.Application.Stocks.Commands.AdjustStock;
using OrderPro.Modules.Inventory.Application.Stocks.Commands.ArchiveStock;
using OrderPro.Modules.Inventory.Application.Stocks.Commands.CreateStock;
using OrderPro.Modules.Inventory.Application.Stocks.Commands.IssueStock;
using OrderPro.Modules.Inventory.Application.Stocks.Commands.ReceiveStock;
using OrderPro.Modules.Inventory.Application.Stocks.Commands.TransferStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetAvailableStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetBulkAvailableStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

namespace OrderPro.Modules.Inventory.Presentation.Stocks;

internal sealed class GetStocks : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/stocks", async (
            int page,
            int pageSize,
            Guid? warehouseId,
            Guid? productId,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<StockAdminResponse>> result =
                await sender.Send(
                    new GetStocksQuery(page, pageSize, warehouseId, productId, searchTerm ?? string.Empty),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<PaginatedResult<StockAdminResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }
}

internal sealed class GetStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/stocks/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<StockAdminResponse> result = await sender.Send(new GetStockQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<StockAdminResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }
}

internal sealed class GetIntelligenceStocks : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/intelligence/stocks", async (
            Guid? warehouseId,
            Guid? productId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<StockAdminResponse>> result =
                await sender.Send(new GetIntelligenceStocksQuery(warehouseId, productId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<IReadOnlyList<StockAdminResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Intelligence);
    }
}

internal sealed class CreateStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/stocks", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<StockAdminResponse> result = await sender.Send(
                new CreateStockCommand(
                    request.ProductId,
                    request.WarehouseId,
                    request.OpeningQuantity,
                    request.QuarantinedQuantity,
                    request.IdempotencyKey,
                    request.CorrelationId),
                cancellationToken);
            return result.Match(
                stock => Results.Created($"/inventory/admin/stocks/{stock.Id}", stock),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }

    internal sealed class Request
    {
        public Guid ProductId { get; init; }
        public Guid WarehouseId { get; init; }
        public decimal OpeningQuantity { get; init; }
        public decimal QuarantinedQuantity { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public Guid CorrelationId { get; init; }
    }
}

internal sealed class ArchiveStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("inventory/admin/stocks/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new ArchiveStockCommand(id), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }
}

internal sealed class GetAvailableStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/available", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<AvailableStockResponse> result =
                await sender.Send(new GetAvailableStockQuery(request.ProductId, request.WarehouseId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }

    internal sealed class Request
    {
        public Guid ProductId { get; init; }
        public Guid WarehouseId { get; init; }
    }
}

internal sealed class GetBulkAvailableStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/available/bulk", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<AvailableStockResponse>> result = await sender.Send(
                new GetBulkAvailableStockQuery(request.Items ?? []),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }

    internal sealed class Request
    {
        public IReadOnlyList<BulkAvailableStockItem>? Items { get; init; }
    }
}

internal sealed class AdjustStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/stock/adjust", async (
            OperationRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<InventoryOperationResponse> result = await sender.Send(
                new AdjustStockCommand(
                    request.ProductId, request.WarehouseId, request.Quantity,
                    request.IdempotencyKey, request.CorrelationId, request.RowVersion),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }
}

internal sealed class ReceiveStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/stock/receipt", async (
            OperationRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<InventoryOperationResponse> result = await sender.Send(
                new ReceiveStockCommand(
                    request.ProductId, request.WarehouseId, request.Quantity,
                    request.IdempotencyKey, request.CorrelationId, request.RowVersion),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }
}

internal sealed class IssueStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/stock/issue", async (
            OperationRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<InventoryOperationResponse> result = await sender.Send(
                new IssueStockCommand(
                    request.ProductId, request.WarehouseId, request.Quantity,
                    request.IdempotencyKey, request.CorrelationId, request.RowVersion),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }
}

internal sealed class TransferStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/stock/transfer", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<InventoryOperationResponse> result = await sender.Send(
                new TransferStockCommand(
                    request.ProductId,
                    request.SourceWarehouseId,
                    request.DestinationWarehouseId,
                    request.Quantity,
                    request.IdempotencyKey,
                    request.CorrelationId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }

    internal sealed class Request
    {
        public Guid ProductId { get; init; }
        public Guid SourceWarehouseId { get; init; }
        public Guid DestinationWarehouseId { get; init; }
        public decimal Quantity { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public Guid CorrelationId { get; init; }
    }
}

internal sealed class OperationRequest
{
    public Guid ProductId { get; init; }
    public Guid WarehouseId { get; init; }
    public decimal Quantity { get; init; }
    public string IdempotencyKey { get; init; } = string.Empty;
    public Guid CorrelationId { get; init; }
    public string RowVersion { get; init; } = string.Empty;
}
