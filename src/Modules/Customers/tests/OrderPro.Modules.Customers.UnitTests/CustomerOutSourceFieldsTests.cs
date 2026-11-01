using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class CustomerOutSourceFieldsTests
{
    [Fact]
    public void UpdateProfile_updates_and_normalizes_outsource_fields()
    {
        Customer customer = CustomerFactory.Create();

        Result result = customer.UpdateProfile(
            customer.Name,
            customer.FirstName,
            customer.LastName,
            customer.NationalCode,
            customer.EconomicCode,
            customer.RegistrationNumber,
            customer.Phone,
            customer.Address,
            customer.PostalCode,
            " external-42 ",
            " suspended ",
            17,
            customer.IsActive,
            DateTime.UtcNow);

        Assert.True(result.IsSuccess);
        Assert.Equal("external-42", customer.OutSourceID);
        Assert.Equal("suspended", customer.OutSourceStatusID);
        Assert.Equal(17, customer.OutSourceCompanyID);
    }
}
