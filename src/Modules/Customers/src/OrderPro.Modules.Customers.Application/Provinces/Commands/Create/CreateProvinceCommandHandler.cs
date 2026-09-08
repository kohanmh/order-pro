using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Provinces;

namespace OrderPro.Modules.Customers.Application.Provinces.Commands.Create;

internal sealed class CreateProvinceCommandHandler(
    IProvinceRepository provinceRepository,
    IUnitOfWork uow) : ICommandHandler<CreateProvinceCommand, int>
{
    public async Task<Result<int>> Handle(CreateProvinceCommand request, CancellationToken cancellationToken)
    {
        var province = Province.Create(request.CountryId, request.Name, request.Code);

        provinceRepository.Insert(province);

        await uow.SaveChangesAsync(cancellationToken);

        return province.Id;
    }
}