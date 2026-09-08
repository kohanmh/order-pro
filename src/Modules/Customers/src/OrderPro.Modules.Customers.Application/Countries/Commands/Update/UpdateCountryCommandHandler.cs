using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Countries;

namespace OrderPro.Modules.Customers.Application.Countries.Commands.Update;

internal sealed class UpdateCountryCommandHandler(
    ICountryRepository countryRepository,
    IUnitOfWork uow) : ICommandHandler<UpdateCountryCommand>
{
    public async Task<Result> Handle(UpdateCountryCommand request, CancellationToken cancellationToken)
    {
        Country country = await countryRepository.GetAsync(request.CountryId, cancellationToken);

        if (country is null)
        {
            return Result.Failure(CountryErrors.NotFound(request.CountryId));
        }

        country.Update(request.Name, request.Code);

        await uow.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}