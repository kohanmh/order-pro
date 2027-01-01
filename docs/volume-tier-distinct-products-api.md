# قرارداد API شرط تعداد اقلام متفاوت

API مستقل جدیدی ساخته نشد. قراردادهای موجود گسترش یافتند.

## ایجاد و ویرایش پله

فیلدهای اختیاری:

```json
{
  "minDistinctProducts": 4,
  "maxDistinctProducts": 8
}
```

برای مبنای صرفاً سطری:

```json
{
  "calculationBasis": "None",
  "thresholdFrom": null,
  "thresholdTo": null,
  "minDistinctProducts": 4,
  "maxDistinctProducts": 6
}
```

خالی کردن فیلد در ویرایش باید `null` بفرستد تا مقدار قبلی پاک شود.

## وضعیت و پیشرفت

پاسخ وضعیت پله این فیلدهای اختیاری را دارد:

- `distinctProductCount`
- `minDistinctProducts`
- `maxDistinctProducts`
- `missingDistinctProducts`
- `excessDistinctProducts`
- `distinctSatisfied`
- `purchaseSatisfied`
- `distinctProgressPercent`
- `purchaseProgressPercent`

مسیرهای وضعیت موبایل، طرح محصول، پیشنهاد شگفت‌انگیز، پیشنهاد سبد و نقل‌قول تخفیف از همین ارزیابی استفاده می‌کنند.

## Snapshot پاداش

`VolumeRewardDecision` فیلدهای `tierOrder`، `minDistinctProducts`، `maxDistinctProducts` و `actualDistinctProducts` را برای تفسیر سفارش نگه می‌دارد. جدول تاریخی جدید ساخته نشد.
