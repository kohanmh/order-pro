using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Create;

internal sealed class CreateCountryCommandHandler(
    ICountryCommandRepository countryRepository,
    ICustomersUnitOfWork uow,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<CreateCountryCommand, int>
{
    public async Task<Result<int>> Handle(CreateCountryCommand request, CancellationToken cancellationToken)
    {
        Result result = await transactions.ExecuteAsync(uow, async ct => await StageAsync(request, ct),
            TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: cancellationToken);
        return result.IsFailure ? Result.Failure<int>(result.Error) : Result.Success(((Result<Country>)result).Value.Id);
    }

    private async Task<Result<Country>> StageAsync(CreateCountryCommand request, CancellationToken cancellationToken)
    {
        bool isNameUnique = await countryRepository.IsNameUniqueAsync(0, request.Name, cancellationToken);
        if (!isNameUnique)
        {
            return Result.Failure<Country>(CountryErrors.NameAlreadyExists(request.Name));
        }
        bool isCodeUnique = await countryRepository.IsCodeUniqueAsync(0, request.Code, cancellationToken);
        if (!isCodeUnique)
        {
            return Result.Failure<Country>(CountryErrors.CodeAlreadyExists(request.Code));
        }
        var country = Country.Create(request.Name, request.Code);

        countryRepository.Add(country);

        return country;
    }
}
