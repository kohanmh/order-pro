using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Domain.StoreCategories;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Commands.Update;

internal sealed class UpdateStoreCategoryCommandHandler(
    IStoreCategoryRepository categoryRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateStoreCategoryCommand>
{
    public async Task<Result> Handle(UpdateStoreCategoryCommand request, CancellationToken cancellationToken)
    {
        StoreCategory category = await categoryRepository.GetByIdAsync(request.Id, cancellationToken);
        if (category is null)
        {
            return Result.Failure(StoreCategoryErrors.NotFound(request.Id));
        }

        bool isNameUnique = await categoryRepository.IsNameUniqueAsync(request.Name, request.Id, cancellationToken);
        if (!isNameUnique)
        {
            return Result.Failure(StoreCategoryErrors.NameAlreadyExists(request.Name));
        }

        if (request.IsDefault)
        {
            bool hasDefault = await categoryRepository.HasDefaultCategoryAsync(request.Id, cancellationToken);
            if (hasDefault)
            {
                return Result.Failure(StoreCategoryErrors.DefaultCategoryAlreadyExists);
            }
        }

        category.Update(request.Name, request.DiscountPercent, request.IsDefault, request.SortOrder);
        await categoryRepository.ReplaceMethodRestrictionsAsync(
            category.Id,
            IdentifierNormalizer.Normalize(request.AllowedPaymentMethodIds),
            IdentifierNormalizer.Normalize(request.AllowedDeliveryMethodIds),
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}