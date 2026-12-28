# ماتریس کنترل ابزارهای دستیار

همه نام‌ها از `AssistantToolRegistry.Known` است. مجوز از `AssistantToolAccess.Required`. منبع تجاری از Public API همان ماژول Customer است. اگر کنترل به ابزار مربوط نباشد، وضعیت NotApplicable است.

| ابزار | مجوز | منبع | نوشتن | رضایت |
| --- | --- | --- | --- | --- |
| search_products | assistant write + catalog read | Catalog + Pricing + Engagement + Inventory | خیر | NotApplicable |
| browse_catalog | assistant write + catalog read | همان search_products | خیر | NotApplicable |
| get_product_prices | assistant write + catalog read + pricing read | Pricing + Engagement | خیر | NotApplicable |
| get_cart | assistant write + carts write | Ordering | خیر | NotApplicable |
| add_to_cart | assistant write + carts write | Ordering بعد از قیمت و موجودی | بله | لازم |
| remove_from_cart | assistant write + carts write | Ordering | بله | لازم |
| get_recent_orders | assistant write + orders read | Ordering | خیر | NotApplicable |
| get_order_items | assistant write + orders read | Ordering | خیر | NotApplicable |
| get_order_status | assistant write + orders read | Ordering | خیر | NotApplicable |
| reorder_to_cart | assistant write + orders read | Ordering | بله | لازم |
| get_typical_basket | assistant write + orders read | Ordering history | خیر | NotApplicable |
| get_neighbourhood_basket | assistant write + orders read | Ordering aggregate | خیر | NotApplicable |
| fill_cart_from_history | assistant write + carts write | Ordering | بله | لازم |
| fill_shelf_from_filters | assistant write + carts write | Catalog + Ordering | بله | لازم |
| suggest_promoted_repeats | assistant write + orders read | history + Catalog + Pricing + Engagement | خیر | NotApplicable |
| get_wallet_and_credit | assistant write + finance read | Finance | خیر | NotApplicable |
| get_cart_discount_hints | assistant write + carts write + promotions read | Ordering suggestions | خیر | NotApplicable |
| get_cart_discount_suggestions | assistant write + carts write | Ordering suggestions | خیر | NotApplicable |
| propose_customer_memory | assistant write | Assistant memory | بله | لازم |
| get_sales_policy_summary | assistant write + visits write | Sales AI | خیر | NotApplicable |
| detect_sales_opportunities | assistant write + visits write | Sales AI | بله | لازم |
| list_personalized_offers | assistant write + visits write | Sales AI | خیر | NotApplicable |
| generate_personalized_offers | assistant write + visits write | Sales AI | بله | لازم |
| apply_personalized_offer | assistant write + visits write | Sales AI + Ordering | بله | لازم |
| reject_personalized_offer | assistant write + visits write | Sales AI | بله | لازم |
| preview_checkout | assistant write + carts write + checkout write | Ordering | خیر | لازم |
| get_visit_plan | assistant write + visitor app | FieldSales | خیر | NotApplicable |
| complete_visit_mission | assistant write + visitor app | FieldSales | بله | لازم |
| check_availability | assistant write + catalog read | Pricing + Inventory | خیر | NotApplicable |
| suggest_substitutes | assistant write + catalog read | Catalog + Pricing + Inventory | خیر | NotApplicable |
| list_incoming_stock | assistant write + catalog read | Inventory incoming | خیر | NotApplicable |
| get_credit_terms | assistant write + finance read | Finance | خیر | NotApplicable |
| request_credit_offer | assistant write + visits write | Sales AI | بله | لازم |
| schedule_visit_followup | assistant write | Outbound template | بله | لازم |
| get_daily_briefing | assistant write + visits write | Sales AI | خیر | NotApplicable |
| get_scheduled_visit | assistant write + visits write | Sales AI | خیر | NotApplicable |
| apply_visit_draft_to_cart | assistant write + carts write | Ordering | بله | لازم |
| complete_scheduled_visit | assistant write + visits write | Sales AI | بله | لازم |

کنترل کالا، شعبه، قیمت، موجودی و تخفیف برای ابزارهای فروش از همان سرویس Customer است. مقدار دقیق موجودی شعبه به مدل یا مشتری برنمی‌گردد.
