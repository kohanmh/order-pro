# تغییرات قرارداد API تخفیف حجمی

## ثبت و ویرایش تخفیف

`CreateDiscount` و `UpdateDiscount` دیگر `quantityUnit` نمی‌گیرند. ارسال این فیلد لازم نیست و Backend آن را ذخیره نمی‌کند.

پاسخ `GetAdminDiscount` دیگر `quantityUnit` سرآیند ندارد. هر پله همچنان این فیلدها را دارد:

- `tierOrder`
- `calculationBasis`
- `productIds` / `products`
- `minQuantity` / `maxQuantity`
- `rewardKind`
- `percent` / `fixedAmount`
- `giftOptions`

## پیشنهاد کالا و سبد

پله‌های Amazing اکنون `tierId` را هم برمی‌گردانند. `calculationBasis` و `rewardKind` از خود پله می‌آیند.

دلیل پیشنهاد سبد فیلدهای اختیاری زیر را اضافه کرده است:

- `tierId`
- `calculationBasis`
- `rewardKind`

وضعیت صفحه پیشنهاد سبد همان قرارداد قبلی را حفظ می‌کند: `ok`، `empty`، `blocked`، `partial`، `unavailable`.

## وضعیت طرح موبایل

پاسخ وضعیت دیگر واحد سرآیند ندارد. پیشرفت از مبنای هر پله خوانده می‌شود. اعمال جایزه فقط با مبلغ مثبت تشخیص داده نمی‌شود.

## سازگاری

کلاینت قدیمی که `quantityUnit` بفرستد، فیلد اضافه را از دست می‌دهد و ثبت طرح حجمی بدون آن موفق است. کلاینت جدید نباید این فیلد را اجباری کند یا مقدار ساختگی `Piece` بسازد.
