using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Domain.ReadModels.VendorProducts;

namespace OrderPro.Modules.Catalog.Application.VendorProductReadModels.Commands.CreateVendorProductReadModel;

internal sealed class CreateVendorProductReadModelCommandHandler(
    IVendorProductReadModelRepository vendorProductReadModelRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateVendorProductReadModelCommand>
{
    public async Task<Result> Handle(
        CreateVendorProductReadModelCommand request,
        CancellationToken cancellationToken)
    {
        DateTime projectedAtUtc = dateTimeProvider.UtcNow;

        VendorProductReadModel? existing = await vendorProductReadModelRepository.GetAsync(
            request.VendorProductId,
            cancellationToken);

        if (existing is not null)
        {
            existing.Apply(
                request.VendorId,
                request.VendorBranchId,
                request.ProductId,
                request.VendorSku,
                request.MinimumQuantity,
                request.IsActive,
                request.SourceVersion,
                request.SourceUpdatedAtUtc,
                projectedAtUtc);

            return await unitOfWork.SaveAsync(
                VendorProductReadModelErrors.ConcurrencyConflict,
                VendorProductReadModelErrors.Conflict,
                cancellationToken);
        }

        var readModel = VendorProductReadModel.Create(
            request.VendorProductId,
            request.VendorId,
            request.VendorBranchId,
            request.ProductId,
            request.VendorSku,
            request.MinimumQuantity,
            request.IsActive,
            request.SourceVersion,
            request.SourceUpdatedAtUtc,
            projectedAtUtc);

        vendorProductReadModelRepository.Insert(readModel);

        return await unitOfWork.SaveAsync(
            VendorProductReadModelErrors.ConcurrencyConflict,
            VendorProductReadModelErrors.Conflict,
            cancellationToken);
    }
}
