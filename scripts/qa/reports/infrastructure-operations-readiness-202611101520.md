# گزارش آمادگی زیرساخت و عملیات

تاریخ اجرا: 2026-11-10 15:20 به وقت تهران  
محیط: Local QA/Development  
API: `http://localhost:5000`  
دیتابیس برنامه: `OrderProDb` (غیرProduction طبق اعلام کاربر)  
هیچ کد Production تغییر نکرد.

## نتیجه فعلی

| قابلیت | نتیجه فعلی | مدرک |
|---|---|---|
| SQL Server | PASS | `/health` با وضعیت Healthy |
| Redis | PASS | `/health` با وضعیت Healthy |
| RabbitMQ دسترسی پایه | PASS | `/health` و RabbitMQ Management پاسخ می‌دهند |
| Health Endpoint | PASS | `scripts/qa/health-gate.ps1` با HTTP 200 و همه Entryها Healthy |
| Keycloak Health | PASS | OpenID discovery در `/.well-known/openid-configuration` با HTTP 200 |
| Outbox | PARTIAL | جداول Outbox وجود دارند؛ Ordering=5، Inventory=48، Finance=36 رکورد و Pending=0 |
| DLQ | BLOCKED | Queue/DLQ قابل مشاهده‌ای در Management وجود ندارد و Recovery واقعی اثبات نشد |
| RabbitMQ Fault Recovery | FAIL | توقف Queue تا 20 ثانیه، `/health` همچنان HTTP 200 و RabbitMQ Healthy گزارش کرد |
| Load Test | BLOCKED | `k6` روی QA Runner نصب نیست |
| Backup | PARTIAL | Backup دیتابیس `OrderProDb_Test` روی مسیر سرور SQL با موفقیت ساخته شد |
| Backup Verify | BLOCKED | کاربر SQL مجوز `RESTORE VERIFYONLY` ندارد |
| Restore | BLOCKED | کاربر SQL مجوز `RESTORE DATABASE` ندارد |
| Rollback Deployment | NOT RUN | به Restore موفق و سرویس قابل‌نسخه‌گذاری نیاز دارد |
| Seq | PASS (Container) | Seq در پورت 8081/5341 راه‌اندازی شد |
| Jaeger | PASS (Container) | Jaeger در پورت 16686 راه‌اندازی شد |
| Trace Ingestion | BLOCKED | سرویس `OrderPro.Api` در Jaeger ثبت نشد؛ فقط `jaeger-all-in-one` دیده شد |

## اقدامات بدون تغییر Production

1. اجرای Health Gate و تأیید SQL Server، Redis، RabbitMQ و Keycloak.
2. توقف و راه‌اندازی مجدد RabbitMQ؛ سرویس در پایان به حالت Running برگشت.
3. بررسی Outbox/Inbox در تمام Schemaهای ماژول‌ها.
4. بررسی RabbitMQ Management و Queueهای موجود.
5. نصب/راه‌اندازی کانتینرهای QA برای Seq و Jaeger.
6. آماده‌سازی Backup/Restore Runner برای SQL Authentication و مسیر Backup روی خود SQL Server.
7. اجرای Backup روی `OrderProDb_Test`؛ به `OrderProDb` دست زده نشد.

## اصلاحات QA انجام‌شده

فایل `scripts/qa/backup-restore-rollback.ps1` فقط در بخش QA اصلاح شد:

- پشتیبانی از SQL User/Password از پارامتر یا Environment Variable
- پشتیبانی از Backup Path روی ماشین SQL Server
- فعال‌سازی `sqlcmd -b`
- Fail شدن صحیح اسکریپت هنگام خطای Verify یا Restore

## جمع‌بندی

Health فعلی سبز است، اما وضعیت کلی زیرساخت `NOT READY` باقی می‌ماند؛ چون Health در زمان قطع RabbitMQ خطا را گزارش نکرد، DLQ/Recovery اثبات نشده، Load ابزار ندارد، Backup Verify/Restore مجوز ندارد و Trace واقعی از API در Jaeger مشاهده نشد.

