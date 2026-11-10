# FieldSales — اقدامات QA و وضعیت نهایی

## نسخه و محیط

- Repository: `D:\Projects\fullorderpro\OrderPro`
- Branch: `test-develop`
- Commit: `e8151b68`
- API: `http://localhost:5000`
- Database: `OrderProDb` غیرProduction
- Production code changed: **false**

## تست‌های خودکار

| لایه | Pass | Fail | Error |
|---|---:|---:|---:|
| Unit | 183 | 0 | 0 |
| Contract | 5 | 0 | 0 |
| Integration | 2 | 0 | 0 |
| Architecture | 27 | 0 | 0 |
| **جمع** | **217** | **0** | **0** |

## کارهای QA انجام‌شده

### Stage E2E جدید

فایل زیر اضافه شد:

`D:\Projects\fullorderpro\OrderPro\scripts\qa\fieldsales-stage-e2e.ps1`

سناریوهای اجراشده:

- دریافت Visitor Profile
- دریافت برنامه روزانه
- دریافت Sync
- Start Visit
- GPS Check-in
- Assisted Order
- Assisted Order تکراری
- تکمیل Visit با outcome صحیح
- بررسی وضعیت نهایی Visit

نتیجه:

```text
FieldSales Stage E2E passed
Visit=a9c9f808-b9df-4bcb-9d4c-1ba5ccb67988
AssistedOrder=c6fe1fd2-e332-45ff-aad1-fe713fbfc679
```

### GPS منفی

برای Visit دوم، مختصات `0,0` ارسال شد:

- HTTP `200`
- `verified=false`
- `verification=unverified`
- فاصله تقریبی: `6,621,313.8` متر
- دلیل شکست GPS ثبت شد

Visit با outcome `no_order` بسته شد تا داده QA نیمه‌کاره باقی نماند.

### اصلاح تست موجود

در فایل زیر مقدار outcome اشتباه `order_submitted` به `ordered` اصلاح شد و `assistedOrderId` نیز ارسال می‌شود:

`D:\Projects\fullorderpro\OrderPro\scripts\qa\fieldsales-driver-stage-e2e.ps1`

این اصلاح فقط در اسکریپت QA است.

## یافته مهم Assisted Order

Assisted Order با موفقیت ایجاد و Idempotency آن تأیید شد، اما نتیجه نهایی فقط این است:

```text
assistedOrderStatus = submitted
```

در پاسخ و دیتابیس، Order واقعی Ordering، Cart، Invoice یا Credit Reservation ایجاد نشده است. بنابراین Assisted Order فعلی هنوز مسیر کامل فروش را اثبات نمی‌کند.

## وضعیت قابلیت‌ها

| قابلیت | وضعیت |
|---|---|
| برنامه روزانه Visit | 🟢 Pass |
| دریافت Visit | 🟢 Pass |
| Start Visit | 🟢 Pass |
| GPS معتبر | 🟢 Pass |
| GPS خارج از محدوده | 🟢 Pass؛ `verified=false` ثبت شد |
| Assisted Order Record | 🟢 Pass |
| Assisted Order Idempotency | 🟢 Pass؛ Replay شناسایی شد |
| Visit Completion | 🟢 Pass |
| Offline Sync Read | 🟢 Pass |
| تبدیل Assisted Order به Cart/Order واقعی | 🔴 اثبات‌نشده |
| کنترل Credit مشتری | ⚪ اجرا نشده |
| تطبیق Visitor/Customer/Store با Ordering | 🟡 ناقص |
| GPS Stage واقعی دستگاه | 🟡 فقط مختصات API تست شده |

## موارد باقی‌مانده که به کد Production یا اتصال چندماژولی نیاز دارند

1. Assisted Order باید به Cart/Ordering واقعی متصل شود.
2. پس از ثبت Assisted Order باید Order واقعی ایجاد یا به Cart متصل شود.
3. Credit مشتری باید هنگام ثبت Assisted Order بررسی و Reservation/Release شود.
4. ارتباط Customer، Store، Branch و Assisted Order باید در Ordering/Finance تأیید شود.
5. مبلغ، اقلام و وضعیت Assisted Order باید با Cart، Order، Invoice و Payment قابل تطبیق باشد.
6. تست GPS واقعی دستگاه موبایل و Permissionهای Location لازم است.
7. مسیر Offline Write و Sync کامل با Backend باید جداگانه اجرا شود.
8. اجرای استاندارد `dotnet test` همچنان به مشکل Runner پروژه‌ها وابسته است.

## نتیجه

لایه‌های خودکار و مسیر پایه FieldSales سبز هستند. Visit Lifecycle، GPS و Idempotency با داده QA موفق شدند. اما به‌دلیل نبود اتصال واقعی Assisted Order به Ordering و Finance، وضعیت کلی FieldSales هنوز:

```yaml
Overall: NOT_READY
ProductionCodeChanged: false
```

