using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Update;

internal sealed class UpdateCityCommandHandler(
    IProvinceCommandRepository provinceRepository,
    ICityCommandRepository cityRepository,
    ICustomersUnitOfWork uow,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<UpdateCityCommand>
{
    public Task<Result> Handle(UpdateCityCommand request, CancellationToken cancellationToken) =>
        transactions.ExecuteAsync(uow, ct => StageAsync(request, ct),
            TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: cancellationToken);

    private async Task<Result> StageAsync(UpdateCityCommand request, CancellationToken cancellationToken)
    {
        City city = await cityRepository.GetByIdAsync(request.CityId, cancellationToken);

        if (city is null)
        {
            return Result.Failure(CityErrors.NotFound(request.CityId));
        }

        if (!await provinceRepository.ExistsAsync(parent => parent.Id == request.ProvinceId, cancellationToken))
        {
            return Result.Failure(ProvinceErrors.NotFound(request.ProvinceId));
        }

        bool isDuplicate = await cityRepository.IsDuplicateAsync(request.CityId, request.Name, cancellationToken);
        if (isDuplicate)
        {
            return Result.Failure<int>(CityErrors.NameAlreadyExists(request.Name));
        }

        city.Update(request.ProvinceId, request.Name);

        return Result.Success();
    }
}
