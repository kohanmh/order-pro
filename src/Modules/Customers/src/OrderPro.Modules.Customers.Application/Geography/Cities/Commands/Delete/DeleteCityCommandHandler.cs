using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Delete;

internal sealed class DeleteCityCommandHandler(
    ICityCommandRepository cityRepository,
    ICustomersUnitOfWork uow) : ICommandHandler<DeleteCityCommand>
{
    public async Task<Result> Handle(DeleteCityCommand request, CancellationToken cancellationToken)
    {
        City city = await cityRepository.GetByIdAsync(request.CityId, cancellationToken);

        if (city is null)
        {
            return Result.Failure(CityErrors.NotFound(request.CityId));
        }

        cityRepository.Delete(city);

        await uow.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
