using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Domain.Customers.Events;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class CustomersDomainContractTests
{
    private static readonly DateTime Now = new(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Customer_creation_preserves_the_explicit_identifier_and_emits_the_created_event()
    {
        var id = Guid.NewGuid();
        static Result<Customer> Create(Guid customerId, decimal credit) =>
            Customer.Create(customerId, " Customer ", " abc ", "", "", "", "", "", "", "", "", credit, "", "", null, Now);

        Assert.Equal(CustomerErrors.IdRequired, Create(Guid.Empty, 0).Error);
        Assert.Equal(CustomerErrors.NegativeCreditLimit, Create(id, -0.01m).Error);
        Customer customer = Create(id, 1.235m).Value;
        Assert.Equal((id, "ABC", "Customer", 1.24m), (customer.Id, customer.Code, customer.ToString(), customer.CreditLimit));
        Assert.Equal(id, Assert.IsType<CustomerCreatedDomainEvent>(Assert.Single(customer.DomainEvents())).CustomerId);
        Assert.Equal(1.24m, Customer.NormalizeCredit(1.245m));

        Assert.True(customer.SetCode(" abc ").IsSuccess);
        Assert.Equal(CustomerErrors.CodeImmutable, customer.SetCode("other").Error);
        Assert.Equal("ABC", customer.Code);
        Assert.Single(customer.DomainEvents());
    }

    [Fact]
    public void Credit_event_and_ledger_match_only_the_committed_operation_scope()
    {
        Customer customer = CustomerFactory.WithUsedCredit(60m, 100m, Now);
        customer.ClearDomainEvents();
        var actor = Guid.NewGuid();
        CustomerCreditLedger ledger = customer.ApplyCreditMutation(
            CreditChangeType.Adjust, 50m, null, actor, " correction ", "adjust", Now.AddMinutes(1)).Value;
        CustomerCreditChangedDomainEvent change = Assert.IsType<CustomerCreditChangedDomainEvent>(Assert.Single(customer.DomainEvents()));
        Assert.Equal((customer.Id, "Adjust", ledger.Amount, 60m, 50m, (Guid?)null),
            (change.CustomerId, change.ChangeType, change.Amount, change.BalanceBefore, change.BalanceAfter, change.OrderId));
        Assert.True(ledger.Matches(customer.Id, CreditChangeType.Adjust, ledger.Amount, 50m, null));
        Assert.False(ledger.Matches(customer.Id, CreditChangeType.Consume, null, 50m, null));
        Assert.False(ledger.Matches(customer.Id, CreditChangeType.Adjust, null, 50m, Guid.NewGuid()));
        Assert.True(ledger.MatchesAdjustment(customer.Id, 50.001m, actor, " correction "));
        Assert.False(ledger.MatchesAdjustment(customer.Id, 50m, actor, "changed"));
        Assert.False(ledger.MatchesAdjustment(customer.Id, 50m, Guid.NewGuid(), "correction"));

        Assert.Equal(CustomerErrors.CreditLimitBelowUsed, customer.SetCreditLimit(49.99m).Error);
        Assert.Equal((50m, 100m), (customer.CurrentCredit, customer.CreditLimit));
        Assert.True(customer.SetCreditLimit(50m).IsSuccess);
        Assert.Equal(0m, customer.RemainingCredit);
        Assert.Single(customer.DomainEvents());
    }

    [Fact]
    public void Parameterized_domain_errors_keep_their_public_codes_and_status_categories()
    {
        var id = Guid.NewGuid();
        (Error Error, string Code, ErrorType Type)[] cases =
        [
            (CustomerErrors.NotFound(id), "Customers.NotFound", ErrorType.NotFound),
            (CustomerErrors.CodeAlreadyExists("key"), "Customers.CodeAlreadyExists", ErrorType.Conflict),
            (CustomerErrors.NationalCodeAlreadyExists("key"), "Customers.NationalCodeAlreadyExists", ErrorType.Conflict),
            (CustomerErrors.StoreAccessGrantNotFound(id), "Customers.StoreAccessGrantNotFound", ErrorType.NotFound),
            (CustomerErrors.MembershipNotFound(id), "Customers.MembershipNotFound", ErrorType.NotFound),
            (StoreErrors.NotFound(id), "Stores.NotFound", ErrorType.NotFound),
            (CustomerCategoryErrors.NotFound(id), "CustomerCategories.NotFound", ErrorType.NotFound),
            (CustomerCategoryErrors.SlugAlreadyExists("key"), "CustomerCategories.SlugAlreadyExists", ErrorType.Conflict),
            (StoreCategoryErrors.NotFound(id), "StoreCategories.NotFound", ErrorType.NotFound),
            (StoreCategoryErrors.NameAlreadyExists("key"), "StoreCategories.NameAlreadyExists", ErrorType.Conflict),
            (VendorBranchAccessRequestErrors.NotFound(id), "VendorBranchAccessRequests.NotFound", ErrorType.NotFound),
            (CityErrors.NotFound(42), "Cities.NotFound", ErrorType.NotFound),
            (CityErrors.NameAlreadyExists("key"), "Cities.NameAlreadyExists", ErrorType.Conflict),
            (ProvinceErrors.NotFound(42), "Provinces.NotFound", ErrorType.NotFound),
            (ProvinceErrors.HasAssociatedCities(42), "Provinces.HasAssociatedCities", ErrorType.Conflict),
            (ProvinceErrors.NameAlreadyExists("key"), "Provinces.NameAlreadyExists", ErrorType.Conflict),
            (ProvinceErrors.CodeAlreadyExists("key"), "Provinces.CodeAlreadyExists", ErrorType.Conflict),
            (CountryErrors.NotFound(42), "Countries.NotFound", ErrorType.NotFound),
            (CountryErrors.HasAssociatedProvinces(42), "Countries.HasAssociatedProvinces", ErrorType.Conflict),
            (CountryErrors.NameAlreadyExists("key"), "Countries.NameAlreadyExists", ErrorType.Conflict),
            (CountryErrors.CodeAlreadyExists("key"), "Countries.CodeAlreadyExists", ErrorType.Conflict)
        ];
        Assert.All(cases, item => Assert.Equal((item.Code, item.Type), (item.Error.Code, item.Error.Type)));
    }

    [Fact]
    public void Customer_memberships_location_and_archive_metadata_follow_the_aggregate_lifecycle()
    {
        Customer customer = Customer.Create("Customer", null, "", "", "", "", "", "", "", "", 0, "", "", null, Now).Value;
        var user = Guid.NewGuid();
        var category = Guid.NewGuid();
        customer.GrantMembership(user);
        customer.GrantMembership(user);
        Assert.Equal((customer.Id, user), (Assert.Single(customer.Memberships).CustomerId, Assert.Single(customer.Memberships).UserId));
        customer.ReplaceCategoryMemberships([category, Guid.Empty, category]);
        Assert.Equal(category, Assert.Single(customer.CategoryMemberships).CategoryId);
        customer.ReplaceCategoryMemberships([]);
        Assert.Empty(customer.CategoryMemberships);
        customer.ApplyRegisteredStoreLocation(" Street ", " 12345 ", Now.AddHours(1));
        Assert.Equal(("Street", "12345", Now.AddHours(1)), (customer.Address, customer.PostalCode, customer.UpdatedAt));

        Assert.Equal(CustomerErrors.NotDeleted, customer.Restore(Now).Error);
        Assert.Equal(Now.AddHours(1), customer.UpdatedAt);
        customer.SetActive(false, Now.AddHours(2));
        Assert.False(customer.IsActive);
        customer.SetActive(true, Now.AddHours(3));
        Assert.True(customer.IsActive);
        customer.Delete(user, " duplicate ", Now.AddHours(4));
        customer.Delete(Guid.NewGuid(), "second", Now.AddHours(5));
        Assert.True(customer.IsDeleted);
        Assert.False(customer.IsActive);
        Assert.Equal((user, "duplicate", Now.AddHours(4)), (customer.DeletedByUserId, customer.DeleteReason, customer.DeletedAt));
        Assert.True(customer.Restore(Now.AddHours(6)).IsSuccess);
        Assert.False(customer.IsDeleted);
        Assert.True(customer.IsActive);
        Assert.Null(customer.DeletedAt);
        Assert.Null(customer.DeletedByUserId);
        Assert.Null(customer.DeleteReason);
    }

    [Fact]
    public void Store_rejects_an_invalid_configuration_before_changing_owner_or_state()
    {
        var owner = Guid.NewGuid();
        var replacement = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        Assert.Equal(StoreErrors.CustomerNotFound, Store.Create(Guid.Empty, owner, "Store", "S", Now).Error);
        Assert.Equal(StoreErrors.CodeRequired, Store.Create(owner, "Store", " ", Now).Error);
        Store store = Store.Create(storeId, owner, " Store ", " S ", Now, address: "Old").Value;
        Assert.Equal(StoreErrors.CustomerNotFound, store.AssignCustomer(Guid.Empty).Error);
        Result Configure(decimal latitude, decimal longitude, decimal discount) =>
            store.Configure(" phone ", null, " New ", " postal ", latitude, longitude, null, null, null, null, null, null,
                discount, false, Now.AddHours(1), replacement);

        Assert.Equal(StoreErrors.InvalidLatitude, Configure(-90.01m, 180, 0).Error);
        Assert.Equal(StoreErrors.InvalidLongitude, Configure(-90, 180.01m, 0).Error);
        Assert.Equal(StoreErrors.InvalidDiscountPercent, Configure(-90, 180, 100.01m).Error);
        Assert.Equal((owner, "Old", true, Now), (store.CustomerId, store.Address, store.IsActive, store.UpdatedAt));
        Assert.True(Configure(-90, 180, 100).IsSuccess);
        Assert.Equal((storeId, replacement, "New", -90m, 180m, 100m, false),
            (store.Id, store.CustomerId, store.Address, store.Latitude, store.Longitude, store.DiscountPercent, store.IsActive));
        Assert.True(store.AssignCustomer(owner).IsSuccess);
        store.UpdateIdentity(" New Store ", " NEW ");
        store.RecordRegistration("fingerprint", "connected");
        Assert.Equal((owner, "New Store", "NEW", "fingerprint", "connected"),
            (store.CustomerId, store.Name, store.Code, store.RegistrationFingerprint, store.InitialCoverage));
        Assert.True(store.SetActive(false, Now.AddHours(2)).IsSuccess);
        Assert.Equal(Now.AddHours(1), store.UpdatedAt);
        Assert.True(store.SetActive(true, Now.AddHours(3)).IsSuccess);
        Assert.True(store.IsActive);
        Assert.Equal(Now.AddHours(3), store.UpdatedAt);
    }

    [Fact]
    public void Store_categories_keep_existing_relationship_identity_and_drop_removed_links()
    {
        Store store = Store.Create(Guid.NewGuid(), "Store", "S", Now).Value;
        var retained = Guid.NewGuid();
        var removed = Guid.NewGuid();
        store.ReplaceCategories([retained, removed, Guid.Empty, retained]);
        Assert.Equal(2, store.CategoryMemberships.Count);
        Guid link = Assert.Single(store.CategoryMemberships, membership => membership.CategoryId == retained).Id;
        store.ReplaceCategories([retained]);
        Assert.Equal((link, store.Id, retained),
            (Assert.Single(store.CategoryMemberships).Id, Assert.Single(store.CategoryMemberships).StoreId,
                Assert.Single(store.CategoryMemberships).CategoryId));
        store.ReplaceCategories([]);
        Assert.Empty(store.CategoryMemberships);
    }

    [Fact]
    public void Geography_normalizes_create_values_and_preserves_parent_and_activation_updates()
    {
        var country = Country.Create(" ایران ", " irn ");
        var province = Province.Create(1, " تهران ", " thr ");
        var city = City.Create(2, " کرج ");
        Assert.Equal(("ایران", "IRN", true), (country.Name, country.Code, country.IsActive));
        Assert.Equal((1, "تهران", "THR", true), (province.CountryId, province.Name, province.Code, province.IsActive));
        Assert.Equal((2, "کرج", true), (city.ProvinceId, city.Name, city.IsActive));
        country.Update("Iran", "IR");
        province.Update(3, "Alborz", "ALB");
        city.Update(4, "Karaj");
        country.SetActive(false);
        province.SetActive(false);
        city.SetActive(false);
        Assert.Equal(("Iran", "IR", false), (country.Name, country.Code, country.IsActive));
        Assert.Equal((3, "Alborz", "ALB", false), (province.CountryId, province.Name, province.Code, province.IsActive));
        Assert.Equal((4, "Karaj", false), (city.ProvinceId, city.Name, city.IsActive));
        country.SetActive(true);
        province.SetActive(true);
        city.SetActive(true);
        Assert.True(country.IsActive && province.IsActive && city.IsActive);
    }

    [Fact]
    public void Category_updates_keep_identity_and_apply_sorting_visibility_and_default_flags()
    {
        var customer = CustomerCategory.Create(" Retail ", " RETAIL ", " Desc ", " #123456 ", 1, Now);
        var store = StoreCategory.Create(" Store class ", 0, false);
        Guid customerId = customer.Id;
        Guid storeId = store.Id;
        Assert.Equal(("Retail", "retail", "Desc", "#123456", 1, true),
            (customer.Name, customer.Slug, customer.Description, customer.Color, customer.SortOrder, customer.IsActive));
        Assert.Equal(("Store class", 0m, false, 0), (store.Name, store.DiscountPercent, store.IsDefault, store.SortOrder));

        customer.Update(" Trade ", " TRADE ", " Revised ", " #FFFFFF ", 2);
        customer.SetActive(false);
        store.Update(" Default ", 100, true, 10);
        Assert.Equal((customerId, "Trade", "trade", "Revised", "#FFFFFF", 2, false),
            (customer.Id, customer.Name, customer.Slug, customer.Description, customer.Color, customer.SortOrder, customer.IsActive));
        Assert.Equal((storeId, "Default", 100m, true, 10), (store.Id, store.Name, store.DiscountPercent, store.IsDefault, store.SortOrder));
    }

    [Theory]
    [InlineData(VendorBranchAccessRequestStatus.Approved)]
    [InlineData(VendorBranchAccessRequestStatus.Rejected)]
    [InlineData(VendorBranchAccessRequestStatus.Cancelled)]
    public void Vendor_request_allows_one_terminal_decision_and_preserves_review_evidence(VendorBranchAccessRequestStatus decision)
    {
        var user = Guid.NewGuid();
        var customer = Guid.NewGuid();
        var store = Guid.NewGuid();
        var vendor = Guid.NewGuid();
        var reviewer = Guid.NewGuid();
        var branch = Guid.NewGuid();
        DateTime reviewed = Now.AddHours(1);
        Assert.Equal(VendorBranchAccessRequestErrors.IdentifiersRequired,
            VendorBranchAccessRequest.Create(user, customer, store, Guid.Empty, Now).Error);
        VendorBranchAccessRequest request = VendorBranchAccessRequest.Create(user, customer, store, vendor, Now).Value;
        Assert.Equal((user, customer, store, vendor, Now, VendorBranchAccessRequestStatus.Pending),
            (request.RequestedByUserId, request.CustomerId, request.StoreId, request.VendorId, request.RequestedAtUtc, request.Status));

        switch (decision)
        {
            case VendorBranchAccessRequestStatus.Approved:
                request.Approve(reviewer, branch, " approved ", reviewed);
                break;
            case VendorBranchAccessRequestStatus.Rejected:
                request.Reject(reviewer, " rejected ", reviewed);
                break;
            default:
                request.Cancel(reviewed);
                break;
        }

        Assert.Equal(decision, request.Status);
        Assert.Equal(reviewed, request.UpdatedAtUtc);
        Assert.Equal(decision == VendorBranchAccessRequestStatus.Approved ? branch : (Guid?)null, request.ApprovedStoreVendorBranchId);
        if (decision == VendorBranchAccessRequestStatus.Cancelled)
        {
            Assert.Null(request.ReviewedByUserId);
            Assert.Null(request.ReviewedAtUtc);
            Assert.Null(request.ReviewNote);
        }
        else
        {
            Assert.Equal(reviewer, request.ReviewedByUserId);
            Assert.Equal(reviewed, request.ReviewedAtUtc);
            Assert.Equal(decision == VendorBranchAccessRequestStatus.Approved ? "approved" : "rejected", request.ReviewNote);
        }

        (VendorBranchAccessRequestStatus, Guid?, DateTime?, string?, Guid?, DateTime?) snapshot = (request.Status, request.ReviewedByUserId, request.ReviewedAtUtc, request.ReviewNote,
            request.ApprovedStoreVendorBranchId, request.UpdatedAtUtc);
        request.Approve(Guid.Empty, Guid.Empty, "replay", reviewed.AddHours(1));
        request.Reject(Guid.Empty, "replay", reviewed.AddHours(1));
        request.Cancel(reviewed.AddHours(1));
        Assert.Equal(snapshot, (request.Status, request.ReviewedByUserId, request.ReviewedAtUtc, request.ReviewNote,
            request.ApprovedStoreVendorBranchId, request.UpdatedAtUtc));

        Assert.Equal(StoreErrors.VendorIdentifiersRequired, StoreVendorBranch.Create(Guid.Empty, store, vendor, branch, vendor).Error);
        StoreVendorBranch mapping = StoreVendorBranch.Create(store, vendor, branch, vendor).Value;
        Assert.Equal((store, vendor, branch), (mapping.StoreId, mapping.VendorId, mapping.VendorBranchId));
    }
}
