using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesLines;

namespace OrderPro.Modules.FieldSales.Application.SalesLineProducts.Commands.Create;

internal sealed class CreateSalesLineCommandHandler(
    ISalesLineCommandRepository salesLines,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateSalesLineCommand, SalesLineResponse>
{
    public async Task<Result<SalesLineResponse>> Handle(
        CreateSalesLineCommand request,
        CancellationToken cancellationToken)
    {
        Result<SalesLine> create = SalesLine.Create(
            request.Name,
            request.Code,
            request.VendorBranchId,
            clock.UtcNow,
            request.OutSourceId);
        if (create.IsFailure)
        {
            return Result.Failure<SalesLineResponse>(create.Error);
        }

        SalesLine line = create.Value;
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

        if (await salesLines.IsCodeTakenAsync(line.Code, null, cancellationToken))
        {
            return Result.Failure<SalesLineResponse>(SalesLineErrors.CodeAlreadyExists);
        }

        salesLines.Add(line);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            SalesLineErrors.CodeAlreadyExists,
            cancellationToken);

        return save.IsFailure ? Result.Failure<SalesLineResponse>(save.Error) : SalesLineMapper.Map(line);
    }
}
