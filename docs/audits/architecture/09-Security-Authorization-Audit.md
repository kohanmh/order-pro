# ممیزی امنیت و مجوز

**احراز هویت**. Host middlewareهای authentication و authorization دارد و ADR از Keycloak به‌عنوان مالک هویت نام می‌برد. [Program.cs L126](<../../../src/API/OrderPro.Api/Program.cs#L126>)

**مجوز**. نمونه Checkout دارای permission مشخص است و operations عمومی باید مبتنی بر قرارداد محصول دسته‌بندی شوند. عملیات تشخیصی Identity در [OP-ARCH-001](13-Findings-Register.md#op-arch-001) ثبت شد. [CheckoutCart.cs L56](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Presentation/Carts/CheckoutCart.cs#L56>)

**دسترسی کسب‌وکار**. Checkout مالکیت Actor و Cart را در Application بررسی می‌کند. این شاهد برای نتیجه‌گیری درباره همه مسیرهای resource ownership، اطلاعات شخصی یا tenant کافی نیست. [CheckoutCartCommandHandler.cs L106](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Application/Carts/Commands/CheckoutCart/CheckoutCartCommandHandler.cs#L106>)

فهرست استاتیک endpointهای دارای AllowAnonymous در ادامه آمده است. هر مورد می‌تواند public-by-design، دارای کنترل مستقل یا نیازمند مرور باشد. بررسی exploit، ردیابی ترافیک یا آزمون دسترسی به محیط انجام نشد.

- [GetCatalogImage.cs](<../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Presentation/ProductImages/GetCatalogImage.cs>)
- [InternalPreviewProductPrice.cs](<../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.Presentation/Promotions/InternalPreviewProductPrice.cs>)
- [InternalPreviewProductPrices.cs](<../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.Presentation/Promotions/InternalPreviewProductPrices.cs>)
- [LoginUser.cs](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/Auth/LoginUser.cs>)
- [LogoutUser.cs](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/Auth/LogoutUser.cs>)
- [OtpEndpoints.cs](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/Auth/OtpEndpoints.cs>)
- [RefreshToken.cs](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/Auth/RefreshToken.cs>)
- [TestEncryption.cs](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/Auth/TestEncryption.cs>)
- [DeactivatePushSubscription.cs](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/PushSubscriptions/DeactivatePushSubscription.cs>)
- [GetActivePushSubscriptions.cs](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/PushSubscriptions/GetActivePushSubscriptions.cs>)
- [GetNotificationContacts.cs](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/PushSubscriptions/GetNotificationContacts.cs>)
- [GetInternalUserProductCategories.cs](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/Users/GetInternalUserProductCategories.cs>)
- [ApplyDeliveryCallback.cs](<../../../src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Presentation/ApplyDeliveryCallback.cs>)
- [EvaluateSendGate.cs](<../../../src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Presentation/EvaluateSendGate.cs>)
- [EnqueueInternalOtp.cs](<../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Presentation/Deliveries/EnqueueInternalOtp.cs>)
- [EnqueueInternalPush.cs](<../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Presentation/Deliveries/EnqueueInternalPush.cs>)
- [GetVapidPublicKey.cs](<../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Presentation/Deliveries/GetVapidPublicKey.cs>)
- [GetMobileVapidPublicKey.cs](<../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Presentation/Mobile/GetMobileVapidPublicKey.cs>)
