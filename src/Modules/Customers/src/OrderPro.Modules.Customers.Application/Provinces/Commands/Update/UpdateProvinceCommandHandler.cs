using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Provinces;

namespace OrderPro.Modules.Customers.Application.Provinces.Commands.Update;

internal sealed class UpdateProvinceCommandHandler(
    IProvinceRepository provinceRepository,
    IUnitOfWork uow) : ICommandHandler<UpdateProvinceCommand>
{
    public async Task<Result> Handle(UpdateProvinceCommand request, CancellationToken cancellationToken)
    {
        Province province = await provinceRepository.GetAsync(request.ProvinceId, cancellationToken);

        if (province is null)
        {
            return Result.Failure(ProvinceErrors.NotFound(request.ProvinceId));
        }

        province.Update(request.CountryId, request.Name, request.Code);

        await uow.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}