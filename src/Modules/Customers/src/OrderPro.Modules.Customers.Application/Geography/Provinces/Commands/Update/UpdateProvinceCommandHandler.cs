using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Update;

internal sealed class UpdateProvinceCommandHandler(
    ICountryCommandRepository countryRepository,
    IProvinceCommandRepository provinceRepository,
    ICustomersUnitOfWork uow,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<UpdateProvinceCommand>
{
    public Task<Result> Handle(UpdateProvinceCommand request, CancellationToken cancellationToken) =>
        transactions.ExecuteAsync(uow, ct => StageAsync(request, ct),
            TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: cancellationToken);

    private async Task<Result> StageAsync(UpdateProvinceCommand request, CancellationToken cancellationToken)
    {
        Province province = await provinceRepository.GetByIdAsync(request.ProvinceId, cancellationToken);

        if (province is null)
        {
            return Result.Failure(ProvinceErrors.NotFound(request.ProvinceId));
        }

        if (!await countryRepository.ExistsAsync(parent => parent.Id == request.CountryId, cancellationToken))
        {
            return Result.Failure(CountryErrors.NotFound(request.CountryId));
        }

        bool isNameUnique = await provinceRepository.IsNameUniqueAsync(request.CountryId, request.ProvinceId, request.Name, cancellationToken);
        if (!isNameUnique)
        {
            return Result.Failure<int>(ProvinceErrors.NameAlreadyExists(request.Name));
        }
        bool isCodeUnique = await provinceRepository.IsCodeUniqueAsync(request.CountryId, request.ProvinceId, request.Code, cancellationToken);
        if (!isCodeUnique)
        {
            return Result.Failure<int>(ProvinceErrors.CodeAlreadyExists(request.Code));
        }
        province.Update(request.CountryId, request.Name, request.Code);

        return Result.Success();
    }
}
