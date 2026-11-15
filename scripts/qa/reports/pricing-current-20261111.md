# گزارش اجرای تازهٔ Pricing — ۲۰ آبان ۱۴۰۵

<div dir="rtl" align="right">

## مبنا

- Backend `develop-test`، Commit `2faa944d`؛ API محلی و `OrderProDb` غیرProduction.
- دادهٔ QA ایزولهٔ این آزمون با پیشوند `QA-PRICING-20261111201258` ساخته شد. شناسه‌ها در `pricing-qa-fixture-current.json` ثبت شدند.
- کد Production تغییر نکرد. یک Product، TaxRate، VendorProduct، VendorPrice، Stock، Order، Invoice و Payment داخلی QA ایجاد/تغییر کرد.

## نتایج

| مورد | نتیجه |
|---|---|
| چهار پروژهٔ تست Pricing | **۵۵ پاس، صفر شکست:** Architecture ۲۷، Contract ۳، Integration ۲، Unit ۲۳ |
| Audit تغییر VendorPrice | قیمت QA از ۱٬۳۰۰٬۰۰۰ به ۱٬۳۵۰٬۰۰۰ تغییر کرد؛ HTTP 204. History با HTTP 200 شامل `created` و `updated`، قیمت‌ها، زمان و شناسهٔ Admin QA بود؛ پاس |
| مالیات غیرصفر | Product با TaxRate ۷٪؛ Quote و Checkout Preview هر دو مبلغ نهایی ۱٬۲۱۵٬۰۰۰ ریال دادند؛ Preview: پایهٔ بدون مالیات ۱٬۲۶۱٬۶۸۲، تخفیف ۱۲۶٬۱۶۸، مالیات ۷۹٬۴۸۶؛ جمع دقیق ۱٬۲۱۵٬۰۰۰ |
| تطبیق Cart و Preview | `Cart.totalMinorUnits=1215000` و `Preview.payableMinorUnits=1215000`؛ پاس |
| تطبیق Order و Invoice | Order `db49b982-0fbd-4144-9cd9-88e755ddc092` به `Approved` رسید؛ Invoice `33e46c51-f19a-4e49-ab86-41ed0009ce6c` با `totalMinorUnits=1215000` صادر شد؛ پاس |
| Payment داخلی QA | `POST /v1/finance/invoices/{id}/payments` با مبلغ ۱٬۲۱۵٬۰۰۰، HTTP 201؛ Invoice به `paid` با `paidMinorUnits=1215000` رسید؛ Payment record همان مبلغ را دارد؛ پاس برای ثبت داخلی |
| Payment Gateway واقعی | **اجرا نشد**؛ این Payment با روش `qa-simulated` ثبت شد و Callback/امضای درگاه Sandbox را اثبات نمی‌کند |

## نقص قطعیِ باقی‌مانده

بعد از تغییر VendorPrice QA به ۱٬۳۵۰٬۰۰۰ و مالیات ۷٪:

- Product detail در Catalog: `basePrice=1261682.24`، `discountPrice=1135514.00`، `finalPrice=1214999.98`.
- Pricing `product-offers/resolve`: `basePrice=1261682.24`، `discountPrice=1135514.02`، `finalPrice=1215000.00`.
- اختلاف نمایش با مسیر سفارش: **۰٫۰۲ ریال**. اختلاف ۰٫۰۶ گزارش قدیمی برای دادهٔ قدیمی بود؛ در دادهٔ تازه ۰٫۰۲ مشاهده شد. هر دو نشان‌دهندهٔ ناهماهنگی سیاست گردکردن Catalog و Pricing هستند.

## اقدام برای Cursor

قاعدهٔ واحد گردکردن قیمت شامل مالیات و تخفیف را در Product detail و Pricing Resolve یکسان کنید؛ سپس یک تست Contract با TaxRate غیرصفر و قیمت دارای اعشار اضافه کنید که `basePrice`، `discountPrice` و `finalPrice` هر دو مسیر را دقیقاً مقایسه کند. پس از آن Cart، Checkout Preview، Order، Invoice و Payment داخلی را دوباره اجرا کنید. Callback درگاه واقعی باید جداگانه در Sandbox آزموده شود.

## وضعیت

**Pricing برای محاسبهٔ Checkout و تطبیق مالی داخلی QA پاس است؛ ماژول از هر لحاظ سبز نیست** تا اختلاف ۰٫۰۲ برطرف و درگاه Sandbox آزموده شود.

</div>
