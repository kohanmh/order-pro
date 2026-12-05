# ممیزی لایه‌ها

Domain در مرز داخلی، Application مالک slice، Infrastructure محل composition و Presentation ثبت endpoint است. graph در گزارش 01 امکان بررسی تمام مراجع صریح را می‌دهد. در سطح پروژه‌های تولید، 26 مرجع برون‌ماژولی ثبت شده است. اختلاف قابل اثبات مربوط به PublicApi و SQL است. تفکیک DataImport بر اساس composition واقعی ارزیابی شده و نبود Presentation مستقل به عنوان نقص ثبت نشده است.

- Presentation عملیات تشخیصی رمزنگاری دارد. [OP-ARCH-001](13-Findings-Register.md#op-arch-001)
- Query در FieldSales SQL خارجی را اجرا می‌کند. [OP-ARCH-003](13-Findings-Register.md#op-arch-003)
- Checkout orchestration چند مرحله‌ای با مرزهای consistency در یک Handler دارد. [OP-ARCH-008](13-Findings-Register.md#op-arch-008)
- کشف نقش‌های Framework و استفاده از DI به بررسی package و نمونه composition محدود است. درباره زائد بودن wrapperها بدون trace مصرف حکم داده نشده است.
