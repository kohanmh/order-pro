using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Delete;

internal sealed class DeleteCustomerCategoryCommandHandler(
    ICustomerCategoryCommandRepository categoryRepository,
    ICustomersUnitOfWork unitOfWork) : ICommandHandler<DeleteCustomerCategoryCommand>
{
    public async Task<Result> Handle(DeleteCustomerCategoryCommand request, CancellationToken cancellationToken)
    {
        CustomerCategory? category = await categoryRepository.GetByIdAsync(request.Id, cancellationToken);

        if (category is null)
        {
            return Result.Failure(CustomerCategoryErrors.NotFound(request.Id));
        }

        categoryRepository.Delete(category);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
