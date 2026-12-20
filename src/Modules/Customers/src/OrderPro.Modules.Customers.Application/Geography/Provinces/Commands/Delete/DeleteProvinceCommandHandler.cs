using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Delete;

internal sealed class DeleteProvinceCommandHandler(
    IProvinceCommandRepository provinceRepository,
    ICityCommandRepository cityRepository,
    ICustomersUnitOfWork uow) : ICommandHandler<DeleteProvinceCommand>
{
    public async Task<Result> Handle(DeleteProvinceCommand request, CancellationToken cancellationToken)
    {
        Province province = await provinceRepository.GetByIdAsync(request.ProvinceId, cancellationToken);

        if (province is null)
        {
            return Result.Failure(ProvinceErrors.NotFound(request.ProvinceId));
        }

        bool hasCities = await cityRepository.HasCitiesInProvinceAsync(request.ProvinceId, cancellationToken);
        if (hasCities)
        {
            return Result.Failure(ProvinceErrors.HasAssociatedCities(request.ProvinceId));
        }

        provinceRepository.Delete(province);

        await uow.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
