using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Update;

internal sealed class UpdateCountryCommandHandler(
    ICountryCommandRepository countryRepository,
    ICustomersUnitOfWork uow) : ICommandHandler<UpdateCountryCommand>
{
    public async Task<Result> Handle(UpdateCountryCommand request, CancellationToken cancellationToken)
    {
        Country country = await countryRepository.GetByIdAsync(request.CountryId, cancellationToken);

        if (country is null)
        {
            return Result.Failure(CountryErrors.NotFound(request.CountryId));
        }

        bool isNameUnique = await countryRepository.IsNameUniqueAsync(request.CountryId, request.Name, cancellationToken);
        if (!isNameUnique)
        {
            return Result.Failure<int>(CountryErrors.NameAlreadyExists(request.Name));
        }
        bool isCodeUnique = await countryRepository.IsCodeUniqueAsync(request.CountryId, request.Code, cancellationToken);
        if (!isCodeUnique)
        {
            return Result.Failure<int>(CountryErrors.CodeAlreadyExists(request.Code));
        }

        country.Update(request.Name, request.Code);

        await uow.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
