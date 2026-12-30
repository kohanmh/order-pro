using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Create;

internal sealed class CreateCityCommandHandler(
    IProvinceCommandRepository provinceRepository,
    ICityCommandRepository cityRepository,
    ICustomersUnitOfWork uow,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<CreateCityCommand, int>
{
    public async Task<Result<int>> Handle(CreateCityCommand request, CancellationToken cancellationToken)
    {
        Result result = await transactions.ExecuteAsync(uow, async ct => await StageAsync(request, ct),
            TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: cancellationToken);
        return result.IsFailure ? Result.Failure<int>(result.Error) : Result.Success(((Result<City>)result).Value.Id);
    }

    private async Task<Result<City>> StageAsync(CreateCityCommand request, CancellationToken cancellationToken)
    {
        if (!await provinceRepository.ExistsAsync(parent => parent.Id == request.ProvinceId, cancellationToken))
        {
            return Result.Failure<City>(ProvinceErrors.NotFound(request.ProvinceId));
        }

        bool isDuplicate = await cityRepository.IsDuplicateAsync(0, request.Name, cancellationToken);
        if (isDuplicate)
        {
            return Result.Failure<City>(CityErrors.NameAlreadyExists(request.Name));
        }

        var city = City.Create(request.ProvinceId, request.Name);

        cityRepository.Add(city);

        return city;
    }
}
