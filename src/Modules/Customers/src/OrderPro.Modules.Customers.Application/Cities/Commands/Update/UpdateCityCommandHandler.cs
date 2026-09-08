using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Cities.Commands.Update;

internal sealed class UpdateCityCommandHandler(
    ICityRepository cityRepository,
    IUnitOfWork uow) : ICommandHandler<UpdateCityCommand>
{
    public async Task<Result> Handle(UpdateCityCommand request, CancellationToken cancellationToken)
    {
        City city = await cityRepository.GetAsync(request.CityId, cancellationToken);

        if (city is null)
        {
            return Result.Failure(CityErrors.NotFound(request.CityId));
        }

        city.Update(request.ProvinceId, request.Name);

        await uow.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}