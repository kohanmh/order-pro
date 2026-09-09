using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.CustomerCategories;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Delete;

internal sealed class DeleteCustomerCategoryCommandHandler(
    ICustomerCategoryRepository categoryRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<DeleteCustomerCategoryCommand>
{
    public async Task<Result> Handle(DeleteCustomerCategoryCommand request, CancellationToken cancellationToken)
    {
        CustomerCategory? category = await categoryRepository.GetAsync(request.Id, cancellationToken);

        if (category is null)
        {
            return Result.Failure(CustomerCategoryErrors.NotFound(request.Id));
        }

        categoryRepository.Delete(category);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}