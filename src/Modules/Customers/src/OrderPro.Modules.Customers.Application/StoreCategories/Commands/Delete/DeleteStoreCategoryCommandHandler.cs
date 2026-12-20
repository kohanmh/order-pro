using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Commands.Delete;

internal sealed class DeleteStoreCategoryCommandHandler(
    IStoreCategoryCommandRepository categoryRepository,
    ICustomersUnitOfWork unitOfWork) : ICommandHandler<DeleteStoreCategoryCommand>
{
    public async Task<Result> Handle(DeleteStoreCategoryCommand request, CancellationToken cancellationToken)
    {
        StoreCategory category = await categoryRepository.GetByIdAsync(request.Id, cancellationToken);

        if (category is null)
        {
            return Result.Failure(StoreCategoryErrors.NotFound(request.Id));
        }

        //check has stores

        categoryRepository.Delete(category);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}