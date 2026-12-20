using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Create;

internal sealed class CreateCityCommandHandler(
    ICityCommandRepository cityRepository,
    ICustomersUnitOfWork uow) : ICommandHandler<CreateCityCommand, int>
{
    public async Task<Result<int>> Handle(CreateCityCommand request, CancellationToken cancellationToken)
    {
        bool isDuplicate = await cityRepository.IsDuplicateAsync(0, request.Name, cancellationToken);
        if (isDuplicate)
        {
            return Result.Failure<int>(CityErrors.NameAlreadyExists(request.Name));
        }

        var city = City.Create(request.ProvinceId, request.Name);

        cityRepository.Add(city);

        await uow.SaveChangesAsync(cancellationToken);

        return city.Id;
    }
}
