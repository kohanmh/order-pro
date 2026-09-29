using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Domain.StoreCategories;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Commands.Create;

internal sealed class CreateStoreCategoryCommandHandler(
    IStoreCategoryRepository categoryRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateStoreCategoryCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateStoreCategoryCommand request, CancellationToken cancellationToken)
    {
        bool isNameUnique = await categoryRepository.IsNameUniqueAsync(request.Name, Guid.Empty, cancellationToken);
        if (!isNameUnique)
        {
            return Result.Failure<Guid>(StoreCategoryErrors.NameAlreadyExists(request.Name));
        }

        if (request.IsDefault)
        {
            bool hasDefault = await categoryRepository.HasDefaultCategoryAsync(Guid.Empty, cancellationToken);
            if (hasDefault)
            {
                return Result.Failure<Guid>(StoreCategoryErrors.DefaultCategoryAlreadyExists);
            }
        }

        var storeCategory = StoreCategory.Create(
            request.Name,
            request.DiscountPercent,
            request.IsDefault,
            request.SortOrder);

        categoryRepository.Insert(storeCategory);
        await categoryRepository.ReplaceMethodRestrictionsAsync(
            storeCategory.Id,
            IdentifierNormalizer.Normalize(request.AllowedPaymentMethodIds),
            IdentifierNormalizer.Normalize(request.AllowedDeliveryMethodIds),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return storeCategory.Id;
    }
}