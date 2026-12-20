using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Create;

internal sealed class CreateCountryCommandHandler(
    ICountryCommandRepository countryRepository,
    ICustomersUnitOfWork uow) : ICommandHandler<CreateCountryCommand, int>
{
    public async Task<Result<int>> Handle(CreateCountryCommand request, CancellationToken cancellationToken)
    {
        bool isNameUnique = await countryRepository.IsNameUniqueAsync(0, request.Name, cancellationToken);
        if (!isNameUnique)
        {
            return Result.Failure<int>(CountryErrors.NameAlreadyExists(request.Name));
        }
        bool isCodeUnique = await countryRepository.IsCodeUniqueAsync(0, request.Code, cancellationToken);
        if (!isCodeUnique)
        {
            return Result.Failure<int>(CountryErrors.CodeAlreadyExists(request.Code));
        }
        var country = Country.Create(request.Name, request.Code);

        countryRepository.Add(country);

        await uow.SaveChangesAsync(cancellationToken);

        return country.Id;
    }
}
