using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Create;

internal sealed class CreateProvinceCommandHandler(
    ICountryCommandRepository countryRepository,
    IProvinceCommandRepository provinceRepository,
    ICustomersUnitOfWork uow) : ICommandHandler<CreateProvinceCommand, int>
{
    public async Task<Result<int>> Handle(CreateProvinceCommand request, CancellationToken cancellationToken)
    {
        if (!await countryRepository.ExistsAsync(parent => parent.Id == request.CountryId, cancellationToken))
        {
            return Result.Failure<int>(CountryErrors.NotFound(request.CountryId));
        }

        bool isNameUnique = await provinceRepository.IsNameUniqueAsync(request.CountryId, 0, request.Name, cancellationToken);
        if (!isNameUnique)
        {
            return Result.Failure<int>(ProvinceErrors.NameAlreadyExists(request.Name));
        }
        bool isCodeUnique = await provinceRepository.IsCodeUniqueAsync(request.CountryId, 0, request.Code, cancellationToken);
        if (!isCodeUnique)
        {
            return Result.Failure<int>(ProvinceErrors.CodeAlreadyExists(request.Code));
        }
        var province = Province.Create(request.CountryId, request.Name, request.Code);

        provinceRepository.Add(province);

        await uow.SaveChangesAsync(cancellationToken);

        return province.Id;
    }
}
