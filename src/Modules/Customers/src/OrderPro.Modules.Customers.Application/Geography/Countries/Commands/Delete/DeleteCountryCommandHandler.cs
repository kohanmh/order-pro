using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Delete;

internal sealed class DeleteCountryCommandHandler(
    ICountryCommandRepository countryRepository,
    IProvinceCommandRepository provinceRepository,
    ICustomersUnitOfWork uow) : ICommandHandler<DeleteCountryCommand>
{
    public async Task<Result> Handle(DeleteCountryCommand request, CancellationToken cancellationToken)
    {
        Country country = await countryRepository.GetByIdAsync(request.CountryId, cancellationToken);

        if (country is null)
        {
            return Result.Failure(CountryErrors.NotFound(request.CountryId));
        }

        bool hasProvinces = await provinceRepository.HasProvincesInCountryAsync(request.CountryId, cancellationToken);
        if (hasProvinces)
        {
            return Result.Failure(CountryErrors.HasAssociatedProvinces(request.CountryId));
        }

        countryRepository.Delete(country);

        await uow.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
