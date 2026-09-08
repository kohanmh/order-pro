using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Cities.Commands.Create;

internal sealed class CreateCityCommandHandler(
    ICityRepository cityRepository,
    IUnitOfWork uow) : ICommandHandler<CreateCityCommand, int>
{
    public async Task<Result<int>> Handle(CreateCityCommand request, CancellationToken cancellationToken)
    {
        var city = City.Create(request.ProvinceId, request.Name);

        cityRepository.Insert(city);

        await uow.SaveChangesAsync(cancellationToken);

        return city.Id;
    }
}
