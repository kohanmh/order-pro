using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Update;

internal sealed class UpdateCityCommandHandler(
    ICityCommandRepository cityRepository,
    ICustomersUnitOfWork uow) : ICommandHandler<UpdateCityCommand>
{
    public async Task<Result> Handle(UpdateCityCommand request, CancellationToken cancellationToken)
    {
        City city = await cityRepository.GetByIdAsync(request.CityId, cancellationToken);

        if (city is null)
        {
            return Result.Failure(CityErrors.NotFound(request.CityId));
        }

        bool isDuplicate = await cityRepository.IsDuplicateAsync(request.CityId, request.Name, cancellationToken);
        if (isDuplicate)
        {
            return Result.Failure<int>(CityErrors.NameAlreadyExists(request.Name));
        }

        city.Update(request.ProvinceId, request.Name);

        await uow.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
