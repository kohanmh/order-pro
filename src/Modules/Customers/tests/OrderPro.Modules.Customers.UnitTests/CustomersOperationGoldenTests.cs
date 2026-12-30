using System.Globalization;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.RegisterUnverifiedCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.SetCustomerCreditLimit;
using OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.MapStoreVendorBranch;
using OrderPro.Modules.Customers.Application.Stores.Commands.UpdateStore;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class CustomersOperationGoldenTests
{
    private static readonly Guid Actor = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid CustomerId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    private static readonly Guid StoreId = Guid.Parse("30000000-0000-0000-0000-000000000003");
    private static readonly Guid EventId = Guid.Parse("40000000-0000-0000-0000-000000000004");
    private static readonly Guid VerificationId = Guid.Parse("50000000-0000-0000-0000-000000000005");
    private static readonly Guid Vendor = Guid.Parse("60000000-0000-0000-0000-000000000006");
    private static readonly Guid Branch = Guid.Parse("70000000-0000-0000-0000-000000000007");
    private const string Name = "  \u0645\u062d\u0645\u062f  ";
    private const string Key = "  golden-key  ";

    private static readonly CreateCustomerCommand CreateCustomer = new(Actor, " ab ", Name, Key, " ext ", " ok ",
        FirstName: "", LastName: null, EconomicCode: " ", Phone: " 123 ", CreditLimit: 12.3400m,
        CategoryIds: [Branch, Guid.Empty, Vendor, Branch], OutSourceCompanyID: 17, IsActive: false);
    private static readonly UpdateCustomerCommand UpdateCustomer = new(CustomerId, Name, false, " AQID ", Key, " ext ", " ok ",
        FirstName: "", LastName: null, NationalCode: " 001 ", Code: " ab ", OutSourceCompanyID: 17);
    private static readonly SetCustomerCreditLimitCommand CreditLimit = new(CustomerId, 12.3400m, " AQID ", Key);
    private static readonly AdjustCustomerCreditCommand AdjustCredit = new(Actor, CustomerId, 98.765432m, Name, Key);
    private static readonly RegisterUnverifiedCustomerCommand Register = new(EventId, Actor, Name, "");
    private static readonly CreateStoreCommand CreateStore = new(Actor, CustomerId, Name, " x ", Key, Phone: "",
        Fax: null, Address: " \u0646\u0634\u0627\u0646\u06cc ", Latitude: 35.500m, Longitude: 51.12340m, CityId: 7,
        TagCode: " ", NfcTagUid: null, VisitQrCode: " qr ", DiscountPercent: 12.340m,
        CategoryIds: [Vendor, Branch, Branch, Guid.Empty], AllowedPaymentMethodIds: [Branch], AllowedDeliveryMethodIds: null, IsActive: false);
    private static readonly UpdateStoreCommand UpdateStore = new(StoreId, false, " AQID ", Key, 12.340m,
        CustomerId: CustomerId, Name: Name, Code: " x ", Phone: "", Fax: null, Latitude: 35.500m,
        Longitude: 51.12340m, CityId: 7, TagCode: " ", NfcTagUid: null, VisitQrCode: " qr ",
        CategoryIds: [Vendor, Branch, Branch, Guid.Empty], AllowedPaymentMethodIds: [Branch], AllowedDeliveryMethodIds: null);
    private static readonly MapStoreVendorBranchCommand Mapping = new(StoreId, Vendor, Branch, Vendor, Key);
    private static readonly CreateMyStoreCommand MyStore = new(Actor, CustomerId, StoreId, Name, "\u06f1\u06f2\u06f3\u06f4\u06f5\u06f6\u06f7\u06f8\u06f9\u06f0",
        " \u06f1\u06f2 ", " 09\u06f1\u06f2 ", " ", VerificationId);

    // Captured by running the pre-FIX-04 handler projections and actual shared fingerprint code
    // under both cultures before any operation definitions were changed. Do not regenerate from the new factories.
    private const string Expected = """
    {"Culture":"en-US","Identity":{"OperationName":"customers.adjust-credit","ScopeKey":"module","Key":"golden-key"},"Fingerprint":"v2:C0/OSjiC5ytOQmnWgHR4c/9X8JM7fl9Qjh2JYD0zCe8=","CompatibleFingerprints":["0b4fce4a3882e72b4e4269d680747873ff57f0933b7e5f508e1d89603d3309ef"],"HistoricalIdentity":null,"HistoricalFingerprints":null,"RecordId":null,"StoreHistory":null}
    {"Culture":"en-US","Identity":{"OperationName":"customers.create-customer","ScopeKey":"module","Key":"golden-key"},"Fingerprint":"v2:rqRdlkKi1EbIBu9u\u002BcxCeK7UQqs9ryCK5bOTrbA0RA4=","CompatibleFingerprints":["aea45d9642a2d446c806ef6ef9cc4278aed442ab3daf208ae5b393adb034440e"],"HistoricalIdentity":{"OperationName":"customers-mutation","ScopeKey":"module","Key":"golden-key"},"HistoricalFingerprints":null,"RecordId":null,"StoreHistory":null}
    {"Culture":"en-US","Identity":{"OperationName":"customers.register-unverified-customer","ScopeKey":"module","Key":"user-registered:40000000-0000-0000-0000-000000000004"},"Fingerprint":"v2:MH9kugoBl/wxScLva/z5ymNbTE7K2uRV\u002BZpFISlzmSU=","CompatibleFingerprints":["307f64ba0a0197fc3149c2ef6bfcf9ca635b4c4ecadae455f99a452129739925"],"HistoricalIdentity":{"OperationName":"customers-mutation","ScopeKey":"module","Key":"user-registered:40000000-0000-0000-0000-000000000004"},"HistoricalFingerprints":["99ef67d05052c6efee8aaa49403f32ba046fc6faaec2f0e0b02695345f3b782f","99ef67d05052c6efee8aaa49403f32ba046fc6faaec2f0e0b02695345f3b782f"],"RecordId":"40000000-0000-0000-0000-000000000004","StoreHistory":null}
    {"Culture":"en-US","Identity":{"OperationName":"customers.set-credit-limit","ScopeKey":"module","Key":"golden-key"},"Fingerprint":"v2:fxih67Wocj6pHfZtOz6i98J4AGjvwUqPP3TnUq7Jpzc=","CompatibleFingerprints":["7f18a1ebb5a8723ea91df66d3b3ea2f7c2780068efc14a8f3f74e752aec9a737"],"HistoricalIdentity":{"OperationName":"customers-mutation","ScopeKey":"module","Key":"golden-key"},"HistoricalFingerprints":["3b9add830e7d42afd713f0266ceb3e9199235a18a553907bfb1a3bdc22cffef3","3b9add830e7d42afd713f0266ceb3e9199235a18a553907bfb1a3bdc22cffef3"],"RecordId":null,"StoreHistory":null}
    {"Culture":"en-US","Identity":{"OperationName":"customers.update-customer","ScopeKey":"module","Key":"golden-key"},"Fingerprint":"v2:HT4W91rLXun24MOfQnoT23U1w76s\u002Bw4mmvA//eKSaZA=","CompatibleFingerprints":["1d3e16f75acb5ee9f6e0c39f427a13db7535c3beacfb0e269af03ffde2926990"],"HistoricalIdentity":{"OperationName":"customers-mutation","ScopeKey":"module","Key":"golden-key"},"HistoricalFingerprints":["13cf9b75df3a776b51e2301afe7e055919f0290b40b4488837bae2579d79e8d4","13cf9b75df3a776b51e2301afe7e055919f0290b40b4488837bae2579d79e8d4"],"RecordId":null,"StoreHistory":null}
    {"Culture":"en-US","Identity":{"OperationName":"customers.create-my-store","ScopeKey":"module","Key":"30000000-0000-0000-0000-000000000003"},"Fingerprint":"v2:e1GXP1pBbBQ8MKYxCz2gCNDmqPBWW/wFaCmisB349xU=","CompatibleFingerprints":["7b51973f5a416c143c30a6310b3da008d0e6a8f0565bfc056829a2b01df8f715"],"HistoricalIdentity":null,"HistoricalFingerprints":null,"RecordId":null,"StoreHistory":"594def329b525909b610d2c47f09e19c4c9f50a3dc7829f07dded040139641df"}
    {"Culture":"en-US","Identity":{"OperationName":"customers.consume-store-verification","ScopeKey":"module","Key":"50000000-0000-0000-0000-000000000005"},"Fingerprint":"v2:e1GXP1pBbBQ8MKYxCz2gCNDmqPBWW/wFaCmisB349xU=","CompatibleFingerprints":["7b51973f5a416c143c30a6310b3da008d0e6a8f0565bfc056829a2b01df8f715"],"HistoricalIdentity":null,"HistoricalFingerprints":null,"RecordId":null,"StoreHistory":"594def329b525909b610d2c47f09e19c4c9f50a3dc7829f07dded040139641df"}
    {"Culture":"en-US","Identity":{"OperationName":"customers.create-store","ScopeKey":"module","Key":"golden-key"},"Fingerprint":"v2:9WomPDx1eeW\u002B3aArma/aEO2n9R1JQeDR9tB1ePFW50I=","CompatibleFingerprints":["f56a263c3c7579e5bedda02b99afda10eda7f51d4941e0d1f6d07578f156e742"],"HistoricalIdentity":{"OperationName":"customers-mutation","ScopeKey":"module","Key":"golden-key"},"HistoricalFingerprints":null,"RecordId":null,"StoreHistory":null}
    {"Culture":"en-US","Identity":{"OperationName":"customers.map-store-vendor-branch","ScopeKey":"module","Key":"golden-key"},"Fingerprint":"v2:zyOW1garlpu8M52Nvd96MgBOcp0sQW5RJNlw/ia2svc=","CompatibleFingerprints":["cf2396d606ab969bbc339d8dbddf7a32004e729d2c416e5124d970fe26b6b2f7"],"HistoricalIdentity":{"OperationName":"customers-mutation","ScopeKey":"module","Key":"golden-key"},"HistoricalFingerprints":["787f45f5da17d80cdd3e66358c97e19383f11749adbdf560fb43d0bee1bb0d95","787f45f5da17d80cdd3e66358c97e19383f11749adbdf560fb43d0bee1bb0d95"],"RecordId":null,"StoreHistory":null}
    {"Culture":"en-US","Identity":{"OperationName":"customers.update-store","ScopeKey":"module","Key":"golden-key"},"Fingerprint":"v2:/7\u002BWctFvENGDcLiUXxOnL6RLmjK0rbL4G9xz6kAkx4c=","CompatibleFingerprints":["ffbf9672d16f10d18370b8945f13a72fa44b9a32b4adb2f81bdc73ea4024c787"],"HistoricalIdentity":{"OperationName":"customers-mutation","ScopeKey":"module","Key":"golden-key"},"HistoricalFingerprints":["b9ece2e56bdff36ab632f0d9239e83772344ac745112cb8382ac3898924468b5","b9ece2e56bdff36ab632f0d9239e83772344ac745112cb8382ac3898924468b5"],"RecordId":null,"StoreHistory":null}
    {"Culture":"fr-FR","Identity":{"OperationName":"customers.adjust-credit","ScopeKey":"module","Key":"golden-key"},"Fingerprint":"v2:C0/OSjiC5ytOQmnWgHR4c/9X8JM7fl9Qjh2JYD0zCe8=","CompatibleFingerprints":["0b4fce4a3882e72b4e4269d680747873ff57f0933b7e5f508e1d89603d3309ef"],"HistoricalIdentity":null,"HistoricalFingerprints":null,"RecordId":null,"StoreHistory":null}
    {"Culture":"fr-FR","Identity":{"OperationName":"customers.create-customer","ScopeKey":"module","Key":"golden-key"},"Fingerprint":"v2:rqRdlkKi1EbIBu9u\u002BcxCeK7UQqs9ryCK5bOTrbA0RA4=","CompatibleFingerprints":["aea45d9642a2d446c806ef6ef9cc4278aed442ab3daf208ae5b393adb034440e"],"HistoricalIdentity":{"OperationName":"customers-mutation","ScopeKey":"module","Key":"golden-key"},"HistoricalFingerprints":null,"RecordId":null,"StoreHistory":null}
    {"Culture":"fr-FR","Identity":{"OperationName":"customers.register-unverified-customer","ScopeKey":"module","Key":"user-registered:40000000-0000-0000-0000-000000000004"},"Fingerprint":"v2:MH9kugoBl/wxScLva/z5ymNbTE7K2uRV\u002BZpFISlzmSU=","CompatibleFingerprints":["307f64ba0a0197fc3149c2ef6bfcf9ca635b4c4ecadae455f99a452129739925"],"HistoricalIdentity":{"OperationName":"customers-mutation","ScopeKey":"module","Key":"user-registered:40000000-0000-0000-0000-000000000004"},"HistoricalFingerprints":["99ef67d05052c6efee8aaa49403f32ba046fc6faaec2f0e0b02695345f3b782f","99ef67d05052c6efee8aaa49403f32ba046fc6faaec2f0e0b02695345f3b782f"],"RecordId":"40000000-0000-0000-0000-000000000004","StoreHistory":null}
    {"Culture":"fr-FR","Identity":{"OperationName":"customers.set-credit-limit","ScopeKey":"module","Key":"golden-key"},"Fingerprint":"v2:fxih67Wocj6pHfZtOz6i98J4AGjvwUqPP3TnUq7Jpzc=","CompatibleFingerprints":["7f18a1ebb5a8723ea91df66d3b3ea2f7c2780068efc14a8f3f74e752aec9a737"],"HistoricalIdentity":{"OperationName":"customers-mutation","ScopeKey":"module","Key":"golden-key"},"HistoricalFingerprints":["28fe348f65fd044ab90d995b84b84dfa32e56902516e08d3e1b5498a9566cf99","3b9add830e7d42afd713f0266ceb3e9199235a18a553907bfb1a3bdc22cffef3"],"RecordId":null,"StoreHistory":null}
    {"Culture":"fr-FR","Identity":{"OperationName":"customers.update-customer","ScopeKey":"module","Key":"golden-key"},"Fingerprint":"v2:HT4W91rLXun24MOfQnoT23U1w76s\u002Bw4mmvA//eKSaZA=","CompatibleFingerprints":["1d3e16f75acb5ee9f6e0c39f427a13db7535c3beacfb0e269af03ffde2926990"],"HistoricalIdentity":{"OperationName":"customers-mutation","ScopeKey":"module","Key":"golden-key"},"HistoricalFingerprints":["13cf9b75df3a776b51e2301afe7e055919f0290b40b4488837bae2579d79e8d4","13cf9b75df3a776b51e2301afe7e055919f0290b40b4488837bae2579d79e8d4"],"RecordId":null,"StoreHistory":null}
    {"Culture":"fr-FR","Identity":{"OperationName":"customers.create-my-store","ScopeKey":"module","Key":"30000000-0000-0000-0000-000000000003"},"Fingerprint":"v2:e1GXP1pBbBQ8MKYxCz2gCNDmqPBWW/wFaCmisB349xU=","CompatibleFingerprints":["7b51973f5a416c143c30a6310b3da008d0e6a8f0565bfc056829a2b01df8f715"],"HistoricalIdentity":null,"HistoricalFingerprints":null,"RecordId":null,"StoreHistory":"594def329b525909b610d2c47f09e19c4c9f50a3dc7829f07dded040139641df"}
    {"Culture":"fr-FR","Identity":{"OperationName":"customers.consume-store-verification","ScopeKey":"module","Key":"50000000-0000-0000-0000-000000000005"},"Fingerprint":"v2:e1GXP1pBbBQ8MKYxCz2gCNDmqPBWW/wFaCmisB349xU=","CompatibleFingerprints":["7b51973f5a416c143c30a6310b3da008d0e6a8f0565bfc056829a2b01df8f715"],"HistoricalIdentity":null,"HistoricalFingerprints":null,"RecordId":null,"StoreHistory":"594def329b525909b610d2c47f09e19c4c9f50a3dc7829f07dded040139641df"}
    {"Culture":"fr-FR","Identity":{"OperationName":"customers.create-store","ScopeKey":"module","Key":"golden-key"},"Fingerprint":"v2:9WomPDx1eeW\u002B3aArma/aEO2n9R1JQeDR9tB1ePFW50I=","CompatibleFingerprints":["f56a263c3c7579e5bedda02b99afda10eda7f51d4941e0d1f6d07578f156e742"],"HistoricalIdentity":{"OperationName":"customers-mutation","ScopeKey":"module","Key":"golden-key"},"HistoricalFingerprints":null,"RecordId":null,"StoreHistory":null}
    {"Culture":"fr-FR","Identity":{"OperationName":"customers.map-store-vendor-branch","ScopeKey":"module","Key":"golden-key"},"Fingerprint":"v2:zyOW1garlpu8M52Nvd96MgBOcp0sQW5RJNlw/ia2svc=","CompatibleFingerprints":["cf2396d606ab969bbc339d8dbddf7a32004e729d2c416e5124d970fe26b6b2f7"],"HistoricalIdentity":{"OperationName":"customers-mutation","ScopeKey":"module","Key":"golden-key"},"HistoricalFingerprints":["787f45f5da17d80cdd3e66358c97e19383f11749adbdf560fb43d0bee1bb0d95","787f45f5da17d80cdd3e66358c97e19383f11749adbdf560fb43d0bee1bb0d95"],"RecordId":null,"StoreHistory":null}
    {"Culture":"fr-FR","Identity":{"OperationName":"customers.update-store","ScopeKey":"module","Key":"golden-key"},"Fingerprint":"v2:/7\u002BWctFvENGDcLiUXxOnL6RLmjK0rbL4G9xz6kAkx4c=","CompatibleFingerprints":["ffbf9672d16f10d18370b8945f13a72fa44b9a32b4adb2f81bdc73ea4024c787"],"HistoricalIdentity":{"OperationName":"customers-mutation","ScopeKey":"module","Key":"golden-key"},"HistoricalFingerprints":["c887af41f616da4578310392f35070393580b1fde145768b6fc1d21ff1e62328","b9ece2e56bdff36ab632f0d9239e83772344ac745112cb8382ac3898924468b5"],"RecordId":null,"StoreHistory":null}
    """;

    [Fact]
    public async Task All_ten_definitions_preserve_captured_fingerprint_bytes_and_receipt_metadata()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            var vectors = new List<string>();
            foreach (string culture in new[] { "en-US", "fr-FR" })
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                var store = new TestStore();
                GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
                StoreRegistrationDefinition registration = CustomersOperations.PrepareStoreRegistration(MyStore);
                await AddVector(executor, store, vectors, CustomersOperations.AdjustCustomerCredit(AdjustCredit));
                await AddVector(executor, store, vectors, CustomersOperations.CreateCustomer(CreateCustomer).Operation);
                await AddVector(executor, store, vectors, CustomersOperations.RegisterUnverifiedCustomer(Register));
                await AddVector(executor, store, vectors, CustomersOperations.SetCustomerCreditLimit(CreditLimit));
                await AddVector(executor, store, vectors, CustomersOperations.UpdateCustomer(UpdateCustomer));
                await AddVector(executor, store, vectors, MyStoreExecution(registration), registration.HistoricalFingerprint);
                await AddVector(executor, store, vectors, CustomersOperations.ConsumeStoreVerification(registration), registration.HistoricalFingerprint);
                await AddVector(executor, store, vectors, CustomersOperations.CreateStore(CreateStore).Operation);
                await AddVector(executor, store, vectors, CustomersOperations.MapStoreVendorBranch(Mapping));
                await AddVector(executor, store, vectors, CustomersOperations.UpdateStore(UpdateStore).Operation);
                Assert.Empty(store.Completed);
            }
            Assert.Equal(Expected.Replace("\r\n", "\n").Split('\n'), vectors);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public async Task Actor_target_null_and_event_identity_and_canonical_business_fields_keep_their_semantics()
    {
        BusinessIdempotencyRequest create = await Inspect(CustomersOperations.CreateCustomer(CreateCustomer).Operation);
        BusinessIdempotencyRequest changedActor = await Inspect(CustomersOperations.CreateCustomer(CreateCustomer with { ActorUserId = CustomerId }).Operation);
        Assert.NotEqual(create.Fingerprint, changedActor.Fingerprint);
        Assert.Null(changedActor.HistoricalFingerprints);
        Assert.NotEqual(create.Fingerprint, (await Inspect(CustomersOperations.CreateCustomer(CreateCustomer with { ActorUserId = Guid.Empty }).Operation)).Fingerprint);
        Assert.NotEqual(create.Fingerprint, (await Inspect(CustomersOperations.CreateCustomer(CreateCustomer with { FirstName = null }).Operation)).Fingerprint);
        Assert.Equal(create.Fingerprint, (await Inspect(CustomersOperations.CreateCustomer(CreateCustomer with { CategoryIds = [Vendor, Branch], IdempotencyKey = "another" }).Operation)).Fingerprint);
        BusinessIdempotencyRequest limit = await Inspect(CustomersOperations.SetCustomerCreditLimit(CreditLimit));
        Assert.Equal(limit.Fingerprint, (await Inspect(CustomersOperations.SetCustomerCreditLimit(CreditLimit with { CreditLimit = 12.34m }))).Fingerprint);
        Assert.NotEqual(limit.Fingerprint, (await Inspect(CustomersOperations.SetCustomerCreditLimit(CreditLimit with { CustomerId = StoreId }))).Fingerprint);
        BusinessIdempotencyRequest originalEvent = await Inspect(CustomersOperations.RegisterUnverifiedCustomer(Register));
        BusinessIdempotencyRequest otherEvent = await Inspect(CustomersOperations.RegisterUnverifiedCustomer(Register with { EventId = VerificationId }));
        Assert.Equal(originalEvent.Fingerprint, otherEvent.Fingerprint);
        Assert.NotEqual(originalEvent.RecordId, otherEvent.RecordId);
        Assert.NotEqual(originalEvent.Identity.Key, otherEvent.Identity.Key);
        Assert.NotEqual(originalEvent.Fingerprint, (await Inspect(CustomersOperations.RegisterUnverifiedCustomer(Register with { FirstName = "other" }))).Fingerprint);
    }

    [Fact]
    public async Task Store_registration_uses_one_fingerprint_for_two_independent_keys_and_matches_prior_evidence()
    {
        StoreRegistrationDefinition original = CustomersOperations.PrepareStoreRegistration(MyStore);
        StoreRegistrationDefinition normalized = CustomersOperations.PrepareStoreRegistration(MyStore with
        { Name = Name.Trim(), PostalCode = "1234567890", RoleCode = "12", Phone = "0912", Fax = null });
        BusinessIdempotencyRequest primary = await Inspect(MyStoreExecution(original));
        BusinessIdempotencyRequest secondary = await Inspect(CustomersOperations.ConsumeStoreVerification(original));
        Assert.Equal(primary.Fingerprint, secondary.Fingerprint);
        Assert.Equal(primary.Fingerprint, (await Inspect(MyStoreExecution(normalized))).Fingerprint);
        Assert.Equal(StoreId.ToString("D"), primary.Identity.Key);
        Assert.Equal(VerificationId.ToString("D"), secondary.Identity.Key);
        Assert.NotEqual(primary.Identity.OperationName, secondary.Identity.OperationName);
        StoreRegistrationDefinition differentOperation = CustomersOperations.PrepareStoreRegistration(MyStore with { OperationId = EventId });
        BusinessIdempotencyRequest differentVerificationUse = await Inspect(CustomersOperations.ConsumeStoreVerification(differentOperation));
        Assert.Equal(secondary.Identity, differentVerificationUse.Identity);
        Assert.NotEqual(secondary.Fingerprint, differentVerificationUse.Fingerprint);
        Assert.NotEqual(primary.Fingerprint, (await Inspect(MyStoreExecution(CustomersOperations.PrepareStoreRegistration(MyStore with { UserId = Vendor })))).Fingerprint);
        Assert.True(original.MatchesFingerprint("594def329b525909b610d2c47f09e19c4c9f50a3dc7829f07dded040139641df"));
        Assert.True(original.MatchesFingerprint(primary.Fingerprint));
        Assert.True(original.MatchesFingerprint(Assert.Single(primary.CompatibleFingerprints!)));
        Assert.False(original.MatchesFingerprint("unrelated"));
    }

    [Fact]
    public async Task All_operation_definitions_bind_the_existing_resource_based_completion_policy()
    {
        var store = new TestStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        await executor.ExecuteAsync(CustomersOperations.AdjustCustomerCredit(AdjustCredit), (scope, _) =>
        {
            scope.SetResourceReference(Branch);
            return Task.FromResult(Result.Success());
        }, Ct);
        await executor.ExecuteAsync(CustomersOperations.CreateCustomer(CreateCustomer).Operation, _ => Task.FromResult(Result.Success(CustomerId)), Ct);
        await executor.ExecuteAsync(CustomersOperations.RegisterUnverifiedCustomer(Register), _ => Task.FromResult(Result.Success(CustomerId)), Ct);
        await executor.ExecuteAsync(CustomersOperations.SetCustomerCreditLimit(CreditLimit), _ => Task.FromResult(Result.Success()), Ct);
        await executor.ExecuteAsync(CustomersOperations.UpdateCustomer(UpdateCustomer), _ => Task.FromResult(Result.Success()), Ct);
        StoreRegistrationDefinition registration = CustomersOperations.PrepareStoreRegistration(MyStore);
        await executor.ExecuteAsync(MyStoreExecution(registration), async (scope, ct) =>
        {
            Assert.True((await scope.ReserveAdditionalAsync(CustomersOperations.ConsumeStoreVerification(registration), ct)).IsSuccess);
            return Result.Success();
        }, Ct);
        await executor.ExecuteAsync(CustomersOperations.CreateStore(CreateStore).Operation, _ => Task.FromResult(Result.Success(StoreId)), Ct);
        await executor.ExecuteAsync(CustomersOperations.MapStoreVendorBranch(Mapping), _ => Task.FromResult(Result.Success(Branch)), Ct);
        await executor.ExecuteAsync(CustomersOperations.UpdateStore(UpdateStore).Operation, _ => Task.FromResult(Result.Success()), Ct);
        Assert.Equal(new Guid?[] { Branch, CustomerId, CustomerId, CustomerId, CustomerId, StoreId, StoreId, StoreId, Branch, StoreId },
            store.Completed.Select(receipt => receipt.ResourceId));
        Assert.All(store.Completed, receipt =>
        {
            Assert.Equal(1, receipt.ResultVersion);
            Assert.Null(receipt.Payload);
        });
        Assert.Equal(store.Completed[5].CompletedUtc, store.Completed[6].CompletedUtc);
    }

    private static async Task AddVector<TResult>(GenericBusinessIdempotency<CustomersWriteModule> executor, TestStore store,
        List<string> vectors, IdempotencyExecution<CustomersWriteModule, TResult> execution, string? storeHistory = null) where TResult : Result
    {
        await executor.InspectAsync(execution, Ct);
        BusinessIdempotencyRequest request = Assert.IsType<BusinessIdempotencyRequest>(store.Last);
        vectors.Add(JsonSerializer.Serialize(new { Culture = CultureInfo.CurrentCulture.Name, request.Identity, request.Fingerprint, request.CompatibleFingerprints,
            request.HistoricalIdentity, request.HistoricalFingerprints, request.RecordId, StoreHistory = storeHistory }));
    }

    private static async Task<BusinessIdempotencyRequest> Inspect<TResult>(IdempotencyExecution<CustomersWriteModule, TResult> execution) where TResult : Result
    {
        var store = new TestStore();
        await NewExecutor(store).InspectAsync(execution, Ct);
        return Assert.IsType<BusinessIdempotencyRequest>(store.Last);
    }

    private static IdempotencyExecution<CustomersWriteModule, Result> MyStoreExecution(StoreRegistrationDefinition registration) =>
        CustomersOperations.CreateMyStore(registration, (id, _) => Task.FromResult(Result.Success(new CreateMyStoreResponse(id, []))), _ => Task.FromResult<Result<CreateMyStoreResponse>?>(null));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static GenericBusinessIdempotency<CustomersWriteModule> NewExecutor(TestStore store) => new(store, new CustomersIdempotencyPolicy(), new FixedClock());

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow => new(2026, 12, 30, 8, 0, 0, DateTimeKind.Utc);
        public DateTime Now => UtcNow;
    }

    private sealed class TestStore : IBusinessIdempotencyStore<CustomersWriteModule>
    {
        public BusinessIdempotencyRequest? Last { get; private set; }
        public List<IdempotencyCompletion> Completed { get; } = [];
        public Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
        {
            Last = request;
            return Task.FromResult(new BusinessIdempotencyResult(BusinessIdempotencyStatus.Available));
        }
        public Task<IReadOnlyList<BusinessIdempotencyResult>> InspectBatchAsync(
            IReadOnlyList<BusinessIdempotencyRequest> requests, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Last = requests.Count == 0 ? null : requests[^1];
            return Task.FromResult<IReadOnlyList<BusinessIdempotencyResult>>(Enumerable.Range(0, requests.Count)
                .Select(_ => new BusinessIdempotencyResult(BusinessIdempotencyStatus.Available)).ToArray());
        }
        public Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
        {
            Last = request;
            return Task.FromResult(new BusinessIdempotencyResult(BusinessIdempotencyStatus.Reserved));
        }
        public void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null) =>
            throw new InvalidOperationException("Use versioned completion.");
        public void CompleteVersioned(BusinessIdempotencyResult reservation, IdempotencyCompletion completion) => Completed.Add(completion);
    }
}
