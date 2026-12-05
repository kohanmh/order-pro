# تکرار و بدهی فنی

- jobهای پیام با SQL و state transition نزدیک به هم تکرار شده‌اند و رفتار شکست نیز تکرار شده است. اصلاح semantics مقدم بر اشتراک implementation است. [OP-ARCH-002](13-Findings-Register.md#op-arch-002)
- decorator Customers و schema اشتباه با بازبینی وضعیت wiring بررسی شود. [OP-ARCH-006](13-Findings-Register.md#op-arch-006)
- کلاس تهی Ordering مورد حذف کم‌هزینه پس از تأیید مصرف‌کننده است. [OP-ARCH-009](13-Findings-Register.md#op-arch-009)
- گردش Checkout قابل تقسیم بر اساس مرزهای فعلی است. [OP-ARCH-008](13-Findings-Register.md#op-arch-008)

نام‌های همسان repository/DTO یا شکل مشابه مدل در bounded contextهای جدا به عنوان duplication ثبت نشده‌اند. قرارداد رفتاری مستقل دلیل حفظ ساختار جداگانه دارد.
