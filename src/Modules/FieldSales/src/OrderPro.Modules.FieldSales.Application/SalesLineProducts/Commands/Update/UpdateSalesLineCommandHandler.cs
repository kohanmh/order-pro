using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Concurrency;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesLines;

namespace OrderPro.Modules.FieldSales.Application.SalesLineProducts.Commands.Update;

internal sealed class UpdateSalesLineCommandHandler(
    ISalesLineCommandRepository salesLines,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateSalesLineCommand, SalesLineResponse>
{
    public async Task<Result<SalesLineResponse>> Handle(
        UpdateSalesLineCommand request,
        CancellationToken cancellationToken)
    {
        Result<byte[]> version = RowVersionParser.Parse(request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<SalesLineResponse>(version.Error);
        }

        SalesLine? line = await salesLines.GetByIdAsync(request.SalesLineId, cancellationToken);
        if (line is null)
        {
            return Result.Failure<SalesLineResponse>(SalesLineErrors.NotFound(request.SalesLineId));
        }

        Result configured = line.Configure(
            request.Name,
            request.Code,
            request.VendorBranchId,
            request.IsActive,
            clock.UtcNow,
            request.OutSourceId);
        if (configured.IsFailure)
        {
            return Result.Failure<SalesLineResponse>(configured.Error);
        }

        if (await salesLines.IsCodeTakenAsync(line.Code, line.Id, cancellationToken))
        {
            return Result.Failure<SalesLineResponse>(SalesLineErrors.CodeAlreadyExists);
        }

        salesLines.SetOriginalRowVersion(line, version.Value);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            SalesLineErrors.CodeAlreadyExists,
            cancellationToken);

        return save.IsFailure ? Result.Failure<SalesLineResponse>(save.Error) : SalesLineMapper.Map(line);
    }
}
