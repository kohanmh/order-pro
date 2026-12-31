using System;
using System.Collections.Generic;
using System.Text;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesLines;

namespace OrderPro.Modules.FieldSales.Application.SalesLineProducts.Commands.Replace;

internal sealed class ReplaceSalesLineProductsCommandHandler(
    ISalesLineCommandRepository salesLines,
    IUnitOfWork unitOfWork) : ICommandHandler<ReplaceSalesLineProductsCommand, ReplaceSalesLineProductsResponse>
{
    public async Task<Result<ReplaceSalesLineProductsResponse>> Handle(
        ReplaceSalesLineProductsCommand request,
        CancellationToken cancellationToken)
    {
        if (!await salesLines.ExistsAsync(request.SalesLineId, cancellationToken))
        {
            return Result.Failure<ReplaceSalesLineProductsResponse>(SalesLineErrors.NotFound(request.SalesLineId));
        }

        IReadOnlyList<SalesLineProduct> existing =
            await salesLines.GetProductsAsync(request.SalesLineId, cancellationToken);
        salesLines.RemoveProducts(existing);

        Guid[] productIds = request.ProductIds.Distinct().Where(id => id != Guid.Empty).ToArray();
        foreach (Guid productId in productIds)
        {
            salesLines.InsertProduct(SalesLineProduct.Create(request.SalesLineId, productId));
        }

        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<ReplaceSalesLineProductsResponse>(save.Error)
            : new ReplaceSalesLineProductsResponse(request.SalesLineId, productIds.Length);
    }
}
