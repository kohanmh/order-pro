using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Countries;

namespace OrderPro.Modules.Customers.Application.Countries.Commands.Create;

internal sealed class CreateCountryCommandHandler(
    ICountryRepository countryRepository,
    IUnitOfWork uow) : ICommandHandler<CreateCountryCommand, int>
{
    public async Task<Result<int>> Handle(CreateCountryCommand request, CancellationToken cancellationToken)
    {
        var country = Country.Create(request.Name, request.Code);

        countryRepository.Insert(country);

        await uow.SaveChangesAsync(cancellationToken);

        return country.Id;
    }
}