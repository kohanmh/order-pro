# مقایسه عملکرد دستیار

## وضعیت اندازه‌گیری
اندازه‌گیری p95 روی داده واقعی قبل و بعد در این محیط انجام نشد. سناریوی بار با سبد ۲۰ و ۵۰ سطری اجرا نشد. بنابراین دستیابی به هدف‌های زمانی اعلام نمی‌شود.

## آنچه ثبت می‌شود
`AssistantTurnMetric` این مرحله‌ها را با شناسه همبستگی نگه می‌دارد:
- `assistant.scope.resolve`
- `assistant.turn.total`
- `assistant.tool.execution`
- `assistant.catalog.search`
- `assistant.catalog.facts`
- `assistant.pricing.resolve`
- `assistant.inventory.check`
- `assistant.discount.preview`
- `assistant.cart.read`
- `assistant.cart.write`
- `assistant.cart.suggestions`
- `assistant.checkout.preview`
- `assistant.checkout.confirm`
- `assistant.model.response`

شمارنده‌های قبلی تماس سبد، قیمت، بسته‌بندی، موجودی، کاتالوگ و دور مدل حفظ شده‌اند. زمان‌های تو در تو با زمان کل جمع نشده‌اند. مدت تماس مدل روی `assistant.model.response` ثبت می‌شود.

## هدف‌های مهندسی
این اعداد هدف‌اند و شواهد اندازه‌گیری ندارند:
- تعیین محدوده کمتر از ۲۰۰ میلی‌ثانیه
- محصولات و قیمت گروهی کمتر از ۸۰۰ میلی‌ثانیه
- موجودی گروهی کمتر از ۵۰۰ میلی‌ثانیه
- تخفیف گروهی کمتر از ۸۰۰ میلی‌ثانیه
- پیشنهاد مرتبط و افزودن گروهی کمتر از ۱٫۵ ثانیه
