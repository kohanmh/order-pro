# سؤال‌های نیازمند تصمیم Product Owner

| حوزه | سؤال | اثر بر تصمیم فنی |
|---|---|---|
| Ordering / Engagement | وقتی سفارش ثبت شده و تأیید تخفیف موقتاً شکست می‌خورد، کاربر چه وضعیت و چه زمان SLA ببیند؟ | قرارداد recovery و نمایش وضعیت |
| FieldSales / Ordering | در timeline ویزیت کدام سفارش‌ها، چه ترتیب و چه میزان تأخیر پذیرفته است؟ | انتخاب query قرارداد مالک یا projection |
| FieldSales / Pricing | معتبر بودن قلم فروش بر اساس محصول، vendor offering یا لحظه ویزیت سنجیده می‌شود؟ | مالکیت فیلتر و سازگاری قیمت |
| Catalog | قرارداد فهرست برند عمومی برای active-only و ترتیب نام/شناسه چیست؟ | تعیین تغییر در SQL یا assertion |
| Finance / Inventory | چه اثر تکراری یا تغییر ترتیب پیام از دید کسب‌وکار قابل قبول است؟ | تعریف idempotency و reconciliation |
| Identity / Customers | مالک تصمیم دسترسی به محصولات و scope مشتری در تغییر وضعیت چیست؟ | قواعد permission و resource ownership |
| DataImport | retry بخشی از batch باید رکوردهای موفق را حفظ کند یا batch را یکپارچه بازگرداند؟ | مرز transaction و idempotency |
| Assistant / SalesAi / MarketingIntel | حد اختیار پیشنهاد، نگهداری داده و اثر نهایی روی مشتری چیست؟ | مرز read-only، retention و approval عملیات |

این سؤال‌ها وضعیت Requires Business Decision دارند و پاسخ قطعی از مطالعه فنی نمونه‌ای استنتاج نشده است.
