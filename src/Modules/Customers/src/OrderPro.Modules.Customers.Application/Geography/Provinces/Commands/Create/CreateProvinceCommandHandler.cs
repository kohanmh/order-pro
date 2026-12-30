using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Create;

internal sealed class CreateProvinceCommandHandler(
    ICountryCommandRepository countryRepository,
    IProvinceCommandRepository provinceRepository,
    ICustomersUnitOfWork uow,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<CreateProvinceCommand, int>
{
    public async Task<Result<int>> Handle(CreateProvinceCommand request, CancellationToken cancellationToken)
    {
        Result result = await transactions.ExecuteAsync(uow, async ct => await StageAsync(request, ct),
            TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: cancellationToken);
        return result.IsFailure ? Result.Failure<int>(result.Error) : Result.Success(((Result<Province>)result).Value.Id);
    }

    private async Task<Result<Province>> StageAsync(CreateProvinceCommand request, CancellationToken cancellationToken)
    {
        if (!await countryRepository.ExistsAsync(parent => parent.Id == request.CountryId, cancellationToken))
        {
            return Result.Failure<Province>(CountryErrors.NotFound(request.CountryId));
        }

        bool isNameUnique = await provinceRepository.IsNameUniqueAsync(request.CountryId, 0, request.Name, cancellationToken);
        if (!isNameUnique)
        {
            return Result.Failure<Province>(ProvinceErrors.NameAlreadyExists(request.Name));
        }
        bool isCodeUnique = await provinceRepository.IsCodeUniqueAsync(request.CountryId, 0, request.Code, cancellationToken);
        if (!isCodeUnique)
        {
            return Result.Failure<Province>(ProvinceErrors.CodeAlreadyExists(request.Code));
        }
        var province = Province.Create(request.CountryId, request.Name, request.Code);

        provinceRepository.Add(province);

        return province;
    }
}
