using FluentValidation;
using OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Create;
using OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Delete;
using OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Update;
using OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;
using OrderPro.Modules.Customers.Application.Customers.Commands.AssignCustomerCategory;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.DeleteCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.DeleteCustomerMembership;
using OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerAccess;
using OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerMembership;
using OrderPro.Modules.Customers.Application.Customers.Commands.GrantStoreAccess;
using OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;
using OrderPro.Modules.Customers.Application.Customers.Commands.RegisterUnverifiedCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.RemoveCustomerCategory;
using OrderPro.Modules.Customers.Application.Customers.Commands.RestoreCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.SetCustomerCreditLimit;
using OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;
using OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Create;
using OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Delete;
using OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Update;
using OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Create;
using OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Delete;
using OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Update;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Create;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Delete;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Update;
using OrderPro.Modules.Customers.Application.StoreCategories.Commands.Create;
using OrderPro.Modules.Customers.Application.StoreCategories.Commands.Delete;
using OrderPro.Modules.Customers.Application.StoreCategories.Commands.Update;
using OrderPro.Modules.Customers.Application.Stores.Commands.Activation;
using OrderPro.Modules.Customers.Application.Stores.Commands.AssignStoreCategories;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;
using OrderPro.Modules.Customers.Application.Stores.Commands.MapStoreVendorBranch;
using OrderPro.Modules.Customers.Application.Stores.Commands.RemoveStoreCategory;
using OrderPro.Modules.Customers.Application.Stores.Commands.RemoveStoreVendorBranch;
using OrderPro.Modules.Customers.Application.Stores.Commands.UpdateStore;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Commands.Create;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class CustomersValidatorContractTests
{
    private static readonly Guid Id = new("11111111-2222-3333-4444-555555555555");

    [Fact]
    public void AdjustCustomerCredit_validation()
    {
        var valid = new AdjustCustomerCreditCommand(Id, Id, 0, "fixture", "fixture");
        Verify(new AdjustCustomerCreditCommandValidator(), valid, valid with { IdempotencyKey = new string('x', 160) },
            (valid with { ActorUserId = Guid.Empty }, "ActorUserId", "NotEmptyValidator"),
            (valid with { CustomerId = Guid.Empty }, "CustomerId", "NotEmptyValidator"),
            (valid with { Description = "" }, "Description", "NotEmptyValidator"),
            (valid with { IdempotencyKey = "" }, "IdempotencyKey", "NotEmptyValidator"),
            (valid with { IdempotencyKey = new string('x', 161) }, "IdempotencyKey", "MaximumLengthValidator"));
    }

    [Fact]
    public void AssignCustomerCategory_validation()
    {
        var valid = new AssignCustomerCategoryCommand(Id, [Id]);
        Verify(new AssignCustomerCategoryCommandValidator(), valid, valid,
            (valid with { CustomerId = Guid.Empty }, "CustomerId", "NotEmptyValidator"),
            (valid with { CategoryIds = null! }, "CategoryIds", "NotNullValidator"),
            (valid with { CategoryIds = [] }, "CategoryIds", "NotEmptyValidator"),
            (valid with { CategoryIds = [Guid.Empty] }, "CategoryIds[0]", "NotEmptyValidator"));
    }

    [Fact]
    public void AssignStoreCategories_validation()
    {
        var valid = new AssignStoreCategoriesCommand(Id, [Id]);
        Verify(new AssignStoreCategoriesCommandValidator(), valid, valid,
            (valid with { StoreId = Guid.Empty }, "StoreId", "NotEmptyValidator"),
            (valid with { CategoryIds = null! }, "CategoryIds", "NotNullValidator"),
            (valid with { CategoryIds = [] }, "CategoryIds", "NotEmptyValidator"),
            (valid with { CategoryIds = [Guid.Empty] }, "CategoryIds[0]", "NotEmptyValidator"));
    }

    [Fact]
    public void CreateCity_validation()
    {
        var valid = new CreateCityCommand(1, "fixture");
        Verify(new CreateCityCommandValidator(), valid, valid with { ProvinceId = 1, Name = new string('x', 200) },
            (valid with { ProvinceId = 0 }, "ProvinceId", "GreaterThanValidator"),
            (valid with { Name = "" }, "Name", "NotEmptyValidator"),
            (valid with { Name = new string('x', 201) }, "Name", "MaximumLengthValidator"));
    }

    [Fact]
    public void CreateCountry_validation()
    {
        var valid = new CreateCountryCommand("fixture", "fixture");
        Verify(new CreateCountryCommandValidator(), valid, valid with { Name = new string('x', 200), Code = new string('x', 10) },
            (valid with { Name = "" }, "Name", "NotEmptyValidator"),
            (valid with { Name = new string('x', 201) }, "Name", "MaximumLengthValidator"),
            (valid with { Code = "" }, "Code", "NotEmptyValidator"),
            (valid with { Code = new string('x', 11) }, "Code", "MaximumLengthValidator"));
    }

    [Fact]
    public void CreateCustomerCategory_validation()
    {
        var valid = new CreateCustomerCategoryCommand("fixture", "fixture", "fixture", "#112233");
        Verify(new CreateCustomerCategoryCommandValidator(), valid, valid with { Name = new string('x', 200), Slug = new string('x', 250), Color = new string('x', 7), SortOrder = 0 },
            (valid with { Name = "" }, "Name", "NotEmptyValidator"),
            (valid with { Name = new string('x', 201) }, "Name", "MaximumLengthValidator"),
            (valid with { Slug = "" }, "Slug", "NotEmptyValidator"),
            (valid with { Slug = new string('x', 251) }, "Slug", "MaximumLengthValidator"),
            (valid with { Color = "" }, "Color", "NotEmptyValidator"),
            (valid with { Color = new string('x', 8) }, "Color", "MaximumLengthValidator"),
            (valid with { SortOrder = -1 }, "SortOrder", "GreaterThanOrEqualValidator"));
    }

    [Fact]
    public void CreateCustomer_validation()
    {
        var valid = new CreateCustomerCommand(Id, "fixture", "fixture", "fixture", "fixture", "fixture");
        Verify(new CreateCustomerCommandValidator(), valid, valid with { Name = new string('x', 300), IdempotencyKey = new string('x', 160), Code = new string('x', 50), FirstName = new string('x', 150), LastName = new string('x', 150), NationalCode = new string('x', 20), EconomicCode = new string('x', 50), RegistrationNumber = new string('x', 100), Phone = new string('x', 50), PostalCode = new string('x', 20), CreditLimit = 0 },
            (valid with { ActorUserId = Guid.Empty }, "ActorUserId", "NotEmptyValidator"),
            (valid with { Name = "" }, "Name", "NotEmptyValidator"),
            (valid with { Name = new string('x', 301) }, "Name", "MaximumLengthValidator"),
            (valid with { IdempotencyKey = "" }, "IdempotencyKey", "NotEmptyValidator"),
            (valid with { IdempotencyKey = new string('x', 161) }, "IdempotencyKey", "MaximumLengthValidator"),
            (valid with { Code = new string('x', 51) }, "Code", "MaximumLengthValidator"),
            (valid with { FirstName = new string('x', 151) }, "FirstName", "MaximumLengthValidator"),
            (valid with { LastName = new string('x', 151) }, "LastName", "MaximumLengthValidator"),
            (valid with { NationalCode = new string('x', 21) }, "NationalCode", "MaximumLengthValidator"),
            (valid with { EconomicCode = new string('x', 51) }, "EconomicCode", "MaximumLengthValidator"),
            (valid with { RegistrationNumber = new string('x', 101) }, "RegistrationNumber", "MaximumLengthValidator"),
            (valid with { Phone = new string('x', 51) }, "Phone", "MaximumLengthValidator"),
            (valid with { PostalCode = new string('x', 21) }, "PostalCode", "MaximumLengthValidator"),
            (valid with { CreditLimit = -1 }, "CreditLimit", "GreaterThanOrEqualValidator"));
    }

    [Fact]
    public void CreateProvince_validation()
    {
        var valid = new CreateProvinceCommand(1, "fixture", "fixture");
        Verify(new CreateProvinceCommandValidator(), valid, valid with { CountryId = 1, Name = new string('x', 200), Code = new string('x', 50) },
            (valid with { CountryId = 0 }, "CountryId", "GreaterThanValidator"),
            (valid with { Name = "" }, "Name", "NotEmptyValidator"),
            (valid with { Name = new string('x', 201) }, "Name", "MaximumLengthValidator"),
            (valid with { Code = "" }, "Code", "NotEmptyValidator"),
            (valid with { Code = new string('x', 51) }, "Code", "MaximumLengthValidator"));
    }

    [Fact]
    public void CreateStoreCategory_validation()
    {
        var valid = new CreateStoreCategoryCommand("fixture", 0, true);
        Verify(new CreateStoreCategoryCommandValidator(), valid, valid with { Name = new string('x', 100), DiscountPercent = 100, SortOrder = 0 },
            (valid with { Name = "" }, "Name", "NotEmptyValidator"),
            (valid with { Name = new string('x', 101) }, "Name", "MaximumLengthValidator"),
            (valid with { DiscountPercent = -0.01m }, "DiscountPercent", "InclusiveBetweenValidator"),
            (valid with { DiscountPercent = 100.01m }, "DiscountPercent", "InclusiveBetweenValidator"),
            (valid with { SortOrder = -1 }, "SortOrder", "GreaterThanOrEqualValidator"));
    }

    [Fact]
    public void CreateStore_validation()
    {
        var valid = new CreateStoreCommand(Id, Id, "fixture", "fixture", "fixture");
        Verify(new CreateStoreCommandValidator(), valid, valid with { Name = new string('x', 200), Code = new string('x', 50), IdempotencyKey = new string('x', 160), DiscountPercent = 100 },
            (valid with { ActorUserId = Guid.Empty }, "ActorUserId", "NotEmptyValidator"),
            (valid with { CustomerId = Guid.Empty }, "CustomerId", "NotEmptyValidator"),
            (valid with { Name = "" }, "Name", "NotEmptyValidator"),
            (valid with { Name = new string('x', 201) }, "Name", "MaximumLengthValidator"),
            (valid with { Code = "" }, "Code", "NotEmptyValidator"),
            (valid with { Code = new string('x', 51) }, "Code", "MaximumLengthValidator"),
            (valid with { IdempotencyKey = "" }, "IdempotencyKey", "NotEmptyValidator"),
            (valid with { IdempotencyKey = new string('x', 161) }, "IdempotencyKey", "MaximumLengthValidator"),
            (valid with { DiscountPercent = -0.01m }, "DiscountPercent", "InclusiveBetweenValidator"),
            (valid with { DiscountPercent = 100.01m }, "DiscountPercent", "InclusiveBetweenValidator"));
    }

    [Fact]
    public void CreateVendorBranchAccessRequest_validation()
    {
        var valid = new CreateVendorBranchAccessRequestCommand(Id, Id, Id, Id);
        Verify(new CreateVendorBranchAccessRequestCommandValidator(), valid, valid,
            (valid with { VendorId = Guid.Empty }, "VendorId", "NotEmptyValidator"),
            (valid with { StoreId = Guid.Empty }, "StoreId", "NotEmptyValidator"),
            (valid with { CustomerId = Guid.Empty }, "CustomerId", "NotEmptyValidator"),
            (valid with { UserId = Guid.Empty }, "UserId", "NotEmptyValidator"));
    }

    [Fact]
    public void DeleteCity_validation()
    {
        var valid = new DeleteCityCommand(1);
        Verify(new DeleteCityCommandValidator(), valid, valid with { CityId = 1 },
            (valid with { CityId = 0 }, "CityId", "GreaterThanValidator"));
    }

    [Fact]
    public void DeleteCountry_validation()
    {
        var valid = new DeleteCountryCommand(1);
        Verify(new DeleteCountryCommandValidator(), valid, valid with { CountryId = 1 },
            (valid with { CountryId = 0 }, "CountryId", "GreaterThanValidator"));
    }

    [Fact]
    public void DeleteCustomerCategory_validation()
    {
        var valid = new DeleteCustomerCategoryCommand(Id);
        Verify(new DeleteCustomerCategoryCommandValidator(), valid, valid,
            (valid with { Id = Guid.Empty }, "Id", "NotEmptyValidator"));
    }

    [Fact]
    public void DeleteCustomer_validation()
    {
        var valid = new DeleteCustomerCommand(Id);
        Verify(new DeleteCustomerCommandValidator(), valid, valid,
            (valid with { Id = Guid.Empty }, "Id", "NotEmptyValidator"));
    }

    [Fact]
    public void DeleteCustomerMembership_validation()
    {
        var valid = new DeleteCustomerMembershipCommand(Id);
        Verify(new DeleteCustomerMembershipCommandValidator(), valid, valid,
            (valid with { Id = Guid.Empty }, "Id", "NotEmptyValidator"));
    }

    [Fact]
    public void DeleteProvince_validation()
    {
        var valid = new DeleteProvinceCommand(1);
        Verify(new DeleteProvinceCommandValidator(), valid, valid with { ProvinceId = 1 },
            (valid with { ProvinceId = 0 }, "ProvinceId", "GreaterThanValidator"));
    }

    [Fact]
    public void DeleteStoreCategory_validation()
    {
        var valid = new DeleteStoreCategoryCommand(Id);
        Verify(new DeleteStoreCategoryCommandValidator(), valid, valid,
            (valid with { Id = Guid.Empty }, "Id", "NotEmptyValidator"));
    }

    [Fact]
    public void GrantCustomerMembership_validation()
    {
        var valid = new GrantCustomerMembershipCommand(Id, Id);
        Verify(new GrantCustomerMembershipCommandValidator(), valid, valid,
            (valid with { UserId = Guid.Empty }, "UserId", "NotEmptyValidator"),
            (valid with { CustomerId = Guid.Empty }, "CustomerId", "NotEmptyValidator"));
    }

    [Fact]
    public void GrantStoreAccess_validation()
    {
        var valid = new GrantStoreAccessCommand(Id, Id, Id);
        Verify(new GrantStoreAccessCommandValidator(), valid, valid,
            (valid with { UserId = Guid.Empty }, "UserId", "NotEmptyValidator"),
            (valid with { CustomerId = Guid.Empty }, "CustomerId", "NotEmptyValidator"),
            (valid with { StoreId = Guid.Empty }, "StoreId", "NotEmptyValidator"));
    }

    [Fact]
    public void MapStoreVendorBranch_validation()
    {
        var valid = new MapStoreVendorBranchCommand(Id, Id, Id, Id, "fixture");
        Verify(new MapStoreVendorBranchCommandValidator(), valid, valid with { IdempotencyKey = new string('x', 160) },
            (valid with { StoreId = Guid.Empty }, "StoreId", "NotEmptyValidator"),
            (valid with { VendorId = Guid.Empty }, "VendorId", "NotEmptyValidator"),
            (valid with { VendorBranchId = Guid.Empty }, "VendorBranchId", "NotEmptyValidator"),
            (valid with { ActualBranchVendorId = Guid.Empty }, "ActualBranchVendorId", "NotEmptyValidator"),
            (valid with { IdempotencyKey = "" }, "IdempotencyKey", "NotEmptyValidator"),
            (valid with { IdempotencyKey = new string('x', 161) }, "IdempotencyKey", "MaximumLengthValidator"));
    }

    [Fact]
    public void RegisterUnverifiedCustomer_validation()
    {
        var valid = new RegisterUnverifiedCustomerCommand(Id, Id, "fixture", "fixture");
        Verify(new RegisterUnverifiedCustomerCommandValidator(), valid, valid with { FirstName = new string('x', 150), LastName = new string('x', 150) },
            (valid with { EventId = Guid.Empty }, "EventId", "NotEmptyValidator"),
            (valid with { UserId = Guid.Empty }, "UserId", "NotEmptyValidator"),
            (valid with { FirstName = "" }, "FirstName", "NotEmptyValidator"),
            (valid with { FirstName = new string('x', 151) }, "FirstName", "MaximumLengthValidator"),
            (valid with { LastName = new string('x', 151) }, "LastName", "MaximumLengthValidator"));
    }

    [Fact]
    public void RemoveCustomerCategory_validation()
    {
        var valid = new RemoveCustomerCategoryCommand(Id, Id);
        Verify(new RemoveCustomerCategoryCommandValidator(), valid, valid,
            (valid with { CustomerId = Guid.Empty }, "CustomerId", "NotEmptyValidator"),
            (valid with { CategoryId = Guid.Empty }, "CategoryId", "NotEmptyValidator"));
    }

    [Fact]
    public void RemoveStoreCategory_validation()
    {
        var valid = new RemoveStoreCategoryCommand(Id, Id);
        Verify(new RemoveStoreCategoryCommandValidator(), valid, valid,
            (valid with { StoreId = Guid.Empty }, "StoreId", "NotEmptyValidator"),
            (valid with { CategoryId = Guid.Empty }, "CategoryId", "NotEmptyValidator"));
    }

    [Fact]
    public void RemoveStoreVendorBranch_validation()
    {
        var valid = new RemoveStoreVendorBranchCommand(Id, Id);
        Verify(new RemoveStoreVendorBranchCommandValidator(), valid, valid,
            (valid with { StoreId = Guid.Empty }, "StoreId", "NotEmptyValidator"),
            (valid with { Id = Guid.Empty }, "Id", "NotEmptyValidator"));
    }

    [Fact]
    public void RestoreCustomer_validation()
    {
        var valid = new RestoreCustomerCommand(Id);
        Verify(new RestoreCustomerCommandValidator(), valid, valid,
            (valid with { Id = Guid.Empty }, "Id", "NotEmptyValidator"));
    }

    [Fact]
    public void SetCustomerCreditLimit_validation()
    {
        var valid = new SetCustomerCreditLimitCommand(Id, 0, "AQIDBAUGBwg=", "fixture");
        Verify(new SetCustomerCreditLimitCommandValidator(), valid, valid with { CreditLimit = 0, IdempotencyKey = new string('x', 160) },
            (valid with { CustomerId = Guid.Empty }, "CustomerId", "NotEmptyValidator"),
            (valid with { CreditLimit = -1 }, "CreditLimit", "GreaterThanOrEqualValidator"),
            (valid with { RowVersion = "" }, "RowVersion", "NotEmptyValidator"),
            (valid with { IdempotencyKey = "" }, "IdempotencyKey", "NotEmptyValidator"),
            (valid with { IdempotencyKey = new string('x', 161) }, "IdempotencyKey", "MaximumLengthValidator"));
    }

    [Fact]
    public void StoreActivation_validation()
    {
        var valid = new StoreActivationCommand(Id, true);
        Verify(new StoreActivationCommandValidator(), valid, valid,
            (valid with { StoreId = Guid.Empty }, "StoreId", "NotEmptyValidator"));
    }

    [Fact]
    public void UpdateCity_validation()
    {
        var valid = new UpdateCityCommand(1, 1, "fixture");
        Verify(new UpdateCityCommandValidator(), valid, valid with { CityId = 1, ProvinceId = 1, Name = new string('x', 200) },
            (valid with { CityId = 0 }, "CityId", "GreaterThanValidator"),
            (valid with { ProvinceId = 0 }, "ProvinceId", "GreaterThanValidator"),
            (valid with { Name = "" }, "Name", "NotEmptyValidator"),
            (valid with { Name = new string('x', 201) }, "Name", "MaximumLengthValidator"));
    }

    [Fact]
    public void UpdateCountry_validation()
    {
        var valid = new UpdateCountryCommand(1, "fixture", "fixture");
        Verify(new UpdateCountryCommandValidator(), valid, valid with { CountryId = 1, Name = new string('x', 200), Code = new string('x', 10) },
            (valid with { CountryId = 0 }, "CountryId", "GreaterThanValidator"),
            (valid with { Name = "" }, "Name", "NotEmptyValidator"),
            (valid with { Name = new string('x', 201) }, "Name", "MaximumLengthValidator"),
            (valid with { Code = "" }, "Code", "NotEmptyValidator"),
            (valid with { Code = new string('x', 11) }, "Code", "MaximumLengthValidator"));
    }

    [Fact]
    public void UpdateCustomerCategory_validation()
    {
        var valid = new UpdateCustomerCategoryCommand(Id, "fixture", "fixture", "fixture", "#112233", 1, true);
        Verify(new UpdateCustomerCategoryCommandValidator(), valid, valid with { Name = new string('x', 200), Slug = new string('x', 250), Color = new string('x', 7), SortOrder = 0 },
            (valid with { Id = Guid.Empty }, "Id", "NotEmptyValidator"),
            (valid with { Name = "" }, "Name", "NotEmptyValidator"),
            (valid with { Name = new string('x', 201) }, "Name", "MaximumLengthValidator"),
            (valid with { Slug = "" }, "Slug", "NotEmptyValidator"),
            (valid with { Slug = new string('x', 251) }, "Slug", "MaximumLengthValidator"),
            (valid with { Color = "" }, "Color", "NotEmptyValidator"),
            (valid with { Color = new string('x', 8) }, "Color", "MaximumLengthValidator"),
            (valid with { SortOrder = -1 }, "SortOrder", "GreaterThanOrEqualValidator"));
    }

    [Fact]
    public void UpdateCustomer_validation()
    {
        var valid = new UpdateCustomerCommand(Id, "fixture", true, "AQIDBAUGBwg=", "fixture", "fixture", "fixture");
        Verify(new UpdateCustomerCommandValidator(), valid, valid with { Name = new string('x', 300), IdempotencyKey = new string('x', 160), Code = new string('x', 50), FirstName = new string('x', 150), LastName = new string('x', 150), NationalCode = new string('x', 20), EconomicCode = new string('x', 50), RegistrationNumber = new string('x', 100), Phone = new string('x', 50), PostalCode = new string('x', 20) },
            (valid with { Id = Guid.Empty }, "Id", "NotEmptyValidator"),
            (valid with { Name = "" }, "Name", "NotEmptyValidator"),
            (valid with { Name = new string('x', 301) }, "Name", "MaximumLengthValidator"),
            (valid with { RowVersion = "" }, "RowVersion", "NotEmptyValidator"),
            (valid with { IdempotencyKey = "" }, "IdempotencyKey", "NotEmptyValidator"),
            (valid with { IdempotencyKey = new string('x', 161) }, "IdempotencyKey", "MaximumLengthValidator"),
            (valid with { Code = new string('x', 51) }, "Code", "MaximumLengthValidator"),
            (valid with { FirstName = new string('x', 151) }, "FirstName", "MaximumLengthValidator"),
            (valid with { LastName = new string('x', 151) }, "LastName", "MaximumLengthValidator"),
            (valid with { NationalCode = new string('x', 21) }, "NationalCode", "MaximumLengthValidator"),
            (valid with { EconomicCode = new string('x', 51) }, "EconomicCode", "MaximumLengthValidator"),
            (valid with { RegistrationNumber = new string('x', 101) }, "RegistrationNumber", "MaximumLengthValidator"),
            (valid with { Phone = new string('x', 51) }, "Phone", "MaximumLengthValidator"),
            (valid with { PostalCode = new string('x', 21) }, "PostalCode", "MaximumLengthValidator"));
    }

    [Fact]
    public void UpdateProvince_validation()
    {
        var valid = new UpdateProvinceCommand(1, 1, "fixture", "fixture");
        Verify(new UpdateProvinceCommandValidator(), valid, valid with { ProvinceId = 1, CountryId = 1, Name = new string('x', 200), Code = new string('x', 50) },
            (valid with { ProvinceId = 0 }, "ProvinceId", "GreaterThanValidator"),
            (valid with { CountryId = 0 }, "CountryId", "GreaterThanValidator"),
            (valid with { Name = "" }, "Name", "NotEmptyValidator"),
            (valid with { Name = new string('x', 201) }, "Name", "MaximumLengthValidator"),
            (valid with { Code = "" }, "Code", "NotEmptyValidator"),
            (valid with { Code = new string('x', 51) }, "Code", "MaximumLengthValidator"));
    }

    [Fact]
    public void UpdateStoreCategory_validation()
    {
        var valid = new UpdateStoreCategoryCommand(Id, "fixture", 0, true, 1);
        Verify(new UpdateStoreCategoryCommandValidator(), valid, valid with { Name = new string('x', 100), DiscountPercent = 100, SortOrder = 0 },
            (valid with { Id = Guid.Empty }, "Id", "NotEmptyValidator"),
            (valid with { Name = "" }, "Name", "NotEmptyValidator"),
            (valid with { Name = new string('x', 101) }, "Name", "MaximumLengthValidator"),
            (valid with { DiscountPercent = -0.01m }, "DiscountPercent", "InclusiveBetweenValidator"),
            (valid with { DiscountPercent = 100.01m }, "DiscountPercent", "InclusiveBetweenValidator"),
            (valid with { SortOrder = -1 }, "SortOrder", "GreaterThanOrEqualValidator"));
    }

    [Fact]
    public void UpdateStore_validation()
    {
        var valid = new UpdateStoreCommand(Id, true, "AQIDBAUGBwg=", "fixture", 0);
        Assert.Empty(new UpdateStoreCommandValidator().Validate(valid with { CustomerId = Id }).Errors);
        Verify(new UpdateStoreCommandValidator(), valid, valid with { IdempotencyKey = new string('x', 160), DiscountPercent = 100, Name = new string('x', 200), Code = new string('x', 50) },
            (valid with { Id = Guid.Empty }, "Id", "NotEmptyValidator"),
            (valid with { RowVersion = "" }, "RowVersion", "NotEmptyValidator"),
            (valid with { IdempotencyKey = "" }, "IdempotencyKey", "NotEmptyValidator"),
            (valid with { IdempotencyKey = new string('x', 161) }, "IdempotencyKey", "MaximumLengthValidator"),
            (valid with { DiscountPercent = -0.01m }, "DiscountPercent", "InclusiveBetweenValidator"),
            (valid with { DiscountPercent = 100.01m }, "DiscountPercent", "InclusiveBetweenValidator"),
            (valid with { CustomerId = Guid.Empty }, "CustomerId", "NotEmptyValidator"),
            (valid with { Name = new string('x', 201) }, "Name", "MaximumLengthValidator"),
            (valid with { Code = new string('x', 51) }, "Code", "MaximumLengthValidator"));
    }

    [Fact]
    public void GrantCustomerAccess_validation()
    {
        var assignment = new GrantCustomerAccessAssignment(Id, [Guid.NewGuid()]);
        var valid = new GrantCustomerAccessCommand(Id, [assignment]);
        Verify(new GrantCustomerAccessCommandValidator(), valid, valid with { Assignments = [assignment with { StoreIds = [] }] },
            (valid with { UserId = Guid.Empty }, "UserId", "NotEmptyValidator"),
            (valid with { Assignments = [] }, "Assignments", "NotEmptyValidator"),
            (valid with { Assignments = [assignment, assignment] }, "Assignments", "PredicateValidator"),
            (valid with { Assignments = [assignment with { CustomerId = Guid.Empty }] }, "Assignments[0].CustomerId", "NotEmptyValidator"),
            (valid with { Assignments = [assignment with { StoreIds = null! }] }, "Assignments[0].StoreIds", "NotNullValidator"),
            (valid with { Assignments = [assignment with { StoreIds = [Id, Id] }] }, "Assignments[0].StoreIds", "PredicateValidator"),
            (valid with { Assignments = [assignment with { StoreIds = [Id, Guid.Empty] }] }, "Assignments[0].StoreIds[1]", "NotEmptyValidator"));
    }

    [Fact]
    public void ImportCustomers_validation()
    {
        var item = new ImportCustomerItem(Id, ImportCustomerActions.Upsert, "key", "C", "Customer");
        var valid = new ImportCustomersCommand([item]);
        var validator = new ImportCustomersCommandValidator();
        Assert.Empty(validator.Validate(new ImportCustomersCommand([item with
        {
            Action = ImportCustomerActions.Archive, Name = "", Code = ""
        }, item with { Action = ImportCustomerActions.Update, IsDeleted = true, Name = "", Code = "" }])).Errors);
        Verify(validator, valid, new ImportCustomersCommand(Enumerable.Repeat(item, 5_000).ToArray()),
            (valid with { Items = [] }, "Items", "NotEmptyValidator"),
            (valid with { Items = Enumerable.Repeat(item, 5_001).ToArray() }, "Items", "PredicateValidator"),
            (new ImportCustomersCommand([item with { Id = Guid.Empty }]), "Items[0].Id", "NotEmptyValidator"),
            (new ImportCustomersCommand([item with { Action = 0 }]), "Items[0].Action", "PredicateValidator"),
            (new ImportCustomersCommand([item with { IdempotencyKey = "" }]), "Items[0].IdempotencyKey", "NotEmptyValidator"),
            (new ImportCustomersCommand([item with { IdempotencyKey = new string('x', 161) }]), "Items[0].IdempotencyKey", "MaximumLengthValidator"),
            (new ImportCustomersCommand([item with { Name = "" }]), "Items[0].Name", "NotEmptyValidator"),
            (new ImportCustomersCommand([item with { Code = "" }]), "Items[0].Code", "NotEmptyValidator"),
            (new ImportCustomersCommand([item with { CreditLimit = -0.01m }]), "Items[0].CreditLimit", "GreaterThanOrEqualValidator"),
            (new ImportCustomersCommand([item with { Name = new string('x', 301) }]), "Items[0].Name", "MaximumLengthValidator"),
            (new ImportCustomersCommand([item with { Code = new string('x', 51) }]), "Items[0].Code", "MaximumLengthValidator"),
            (new ImportCustomersCommand([item with { FirstName = new string('x', 151) }]), "Items[0].FirstName", "MaximumLengthValidator"),
            (new ImportCustomersCommand([item with { LastName = new string('x', 151) }]), "Items[0].LastName", "MaximumLengthValidator"),
            (new ImportCustomersCommand([item with { NationalCode = new string('x', 21) }]), "Items[0].NationalCode", "MaximumLengthValidator"),
            (new ImportCustomersCommand([item with { EconomicCode = new string('x', 51) }]), "Items[0].EconomicCode", "MaximumLengthValidator"),
            (new ImportCustomersCommand([item with { RegistrationNumber = new string('x', 101) }]), "Items[0].RegistrationNumber", "MaximumLengthValidator"),
            (new ImportCustomersCommand([item with { Phone = new string('x', 51) }]), "Items[0].Phone", "MaximumLengthValidator"),
            (new ImportCustomersCommand([item with { PostalCode = new string('x', 21) }]), "Items[0].PostalCode", "MaximumLengthValidator"),
            (new ImportCustomersCommand([item with { OutSourceID = new string('x', 101) }]), "Items[0].OutSourceID", "MaximumLengthValidator"),
            (new ImportCustomersCommand([item with { OutSourceStatusID = new string('x', 101) }]), "Items[0].OutSourceStatusID", "MaximumLengthValidator"),
            (new ImportCustomersCommand([item with { DeleteReason = new string('x', 501) }]), "Items[0].DeleteReason", "MaximumLengthValidator"));
    }

    [Fact]
    public void ImportStores_validation()
    {
        var item = new ImportStoreItem(Id, ImportStoreActions.Upsert, "key", Id, "Store", "S");
        var valid = new ImportStoresCommand([item]);
        Verify(new ImportStoresCommandValidator(), valid, new ImportStoresCommand(Enumerable.Repeat(item, 5_000).ToArray()),
            (valid with { Items = [] }, "Items", "NotEmptyValidator"),
            (valid with { Items = Enumerable.Repeat(item, 5_001).ToArray() }, "Items", "PredicateValidator"),
            (new ImportStoresCommand([item with { Id = Guid.Empty }]), "Items[0].Id", "NotEmptyValidator"),
            (new ImportStoresCommand([item with { CustomerId = Guid.Empty }]), "Items[0].CustomerId", "NotEmptyValidator"),
            (new ImportStoresCommand([item with { IdempotencyKey = "" }]), "Items[0].IdempotencyKey", "NotEmptyValidator"),
            (new ImportStoresCommand([item with { IdempotencyKey = new string('x', 161) }]), "Items[0].IdempotencyKey", "MaximumLengthValidator"),
            (new ImportStoresCommand([item with { Action = 0 }]), "Items[0].Action", "PredicateValidator"));
    }

    [Fact]
    public void ImportStoreVendorBranches_validation()
    {
        var item = new ImportStoreVendorBranchItem(Id, ImportStoreVendorBranchActions.Upsert, "key", Id, Id, Id);
        var valid = new ImportStoreVendorBranchesCommand([item]);
        Verify(new ImportStoreVendorBranchesCommandValidator(), valid,
            new ImportStoreVendorBranchesCommand(Enumerable.Repeat(item, 5_000).ToArray()),
            (valid with { Items = [] }, "Items", "NotEmptyValidator"),
            (valid with { Items = Enumerable.Repeat(item, 5_001).ToArray() }, "Items", "PredicateValidator"),
            (new ImportStoreVendorBranchesCommand([item with { Id = Guid.Empty }]), "Items[0].Id", "NotEmptyValidator"),
            (new ImportStoreVendorBranchesCommand([item with { StoreId = Guid.Empty }]), "Items[0].StoreId", "NotEmptyValidator"),
            (new ImportStoreVendorBranchesCommand([item with { VendorId = Guid.Empty }]), "Items[0].VendorId", "NotEmptyValidator"),
            (new ImportStoreVendorBranchesCommand([item with { VendorBranchId = Guid.Empty }]), "Items[0].VendorBranchId", "NotEmptyValidator"),
            (new ImportStoreVendorBranchesCommand([item with { IdempotencyKey = "" }]), "Items[0].IdempotencyKey", "NotEmptyValidator"),
            (new ImportStoreVendorBranchesCommand([item with { IdempotencyKey = new string('x', 161) }]), "Items[0].IdempotencyKey", "MaximumLengthValidator"),
            (new ImportStoreVendorBranchesCommand([item with { Action = 0 }]), "Items[0].Action", "PredicateValidator"));
    }

    private static void Verify<T>(
        IValidator<T> validator, T valid, T boundary, params (T Invalid, string Property, string Code)[] cases)
    {
        Assert.Empty(validator.Validate(valid).Errors);
        Assert.Empty(validator.Validate(boundary).Errors);
        foreach ((T invalid, string property, string code) in cases)
        {
            Assert.Contains(validator.Validate(invalid).Errors,
                failure => failure.PropertyName == property && failure.ErrorCode == code);
        }
    }
}
