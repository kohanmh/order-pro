namespace OrderPro.Modules.Assistant.Application.Pricing;਍ഀഀ
/// <summary>਍⼀⼀⼀ 䴀椀爀爀漀爀猀 䌀愀琀愀氀漀最 倀爀漀搀甀挀琀䐀椀猀瀀氀愀礀倀爀椀挀椀渀最 ⼀ 吀愀砀倀漀氀椀挀礀 昀漀爀洀甀氀愀猀 昀漀爀 愀猀猀椀猀琀愀渀琀 氀椀渀攀 愀洀漀甀渀琀猀⸀ഀഀ
/// Does not invent a discount engine — only converts confirmed list + percent into display totals.਍⼀⼀⼀ 㰀⼀猀甀洀洀愀爀礀㸀ഀഀ
internal static class AssistantDisplayPricing਍笀ഀഀ
    internal sealed record LineAmounts(਍        搀攀挀椀洀愀氀 䰀椀猀琀攀搀唀渀椀琀倀爀椀挀攀Ⰰഀഀ
        decimal BaseUnitPrice,਍        搀攀挀椀洀愀氀 䐀椀猀挀漀甀渀琀唀渀椀琀倀爀椀挀攀Ⰰഀഀ
        decimal FinalUnitPrice,਍        搀攀挀椀洀愀氀 䄀洀漀甀渀琀䈀攀昀漀爀攀䐀椀猀挀漀甀渀琀Ⰰഀഀ
        decimal DiscountAmount,਍        搀攀挀椀洀愀氀 吀愀砀䄀洀漀甀渀琀Ⰰഀഀ
        decimal FinalAmount,਍        搀攀挀椀洀愀氀 䔀昀昀攀挀琀椀瘀攀䐀椀猀挀漀甀渀琀倀攀爀挀攀渀琀⤀㬀ഀഀ
਍    椀渀琀攀爀渀愀氀 猀琀愀琀椀挀 䰀椀渀攀䄀洀漀甀渀琀猀 䌀漀洀瀀甀琀攀⠀ഀഀ
        decimal listedUnitPrice,਍        搀攀挀椀洀愀氀 琀愀砀倀攀爀挀攀渀琀Ⰰഀഀ
        decimal discountPercent,਍        椀渀琀 焀甀愀渀琀椀琀礀⤀ഀഀ
    {਍        椀渀琀 焀琀礀 㴀 䴀愀琀栀⸀䴀愀砀⠀　Ⰰ 焀甀愀渀琀椀琀礀⤀㬀ഀഀ
        decimal tax = taxPercent > 0 ? taxPercent : 0m;਍        搀攀挀椀洀愀氀 搀椀猀挀漀甀渀琀 㴀 搀椀猀挀漀甀渀琀倀攀爀挀攀渀琀 㰀 　 㼀 　洀 㨀 䴀愀琀栀⸀䴀椀渀⠀㄀　　洀Ⰰ 搀椀猀挀漀甀渀琀倀攀爀挀攀渀琀⤀㬀ഀഀ
        decimal listed = listedUnitPrice < 0 ? 0m : listedUnitPrice;਍        搀攀挀椀洀愀氀 戀愀猀攀唀渀椀琀 㴀 一攀琀䘀爀漀洀䜀爀漀猀猀⠀氀椀猀琀攀搀Ⰰ 琀愀砀⤀㬀ഀഀ
਍        椀昀 ⠀搀椀猀挀漀甀渀琀 㴀㴀 　洀⤀ഀഀ
        {਍            搀攀挀椀洀愀氀 愀洀漀甀渀琀 㴀 氀椀猀琀攀搀 ⨀ 焀琀礀㬀ഀഀ
            return new LineAmounts(਍                氀椀猀琀攀搀Ⰰഀഀ
                baseUnit,਍                戀愀猀攀唀渀椀琀Ⰰഀഀ
                listed,਍                愀洀漀甀渀琀Ⰰഀഀ
                0m,਍                䴀愀琀栀⸀䴀愀砀⠀　洀Ⰰ 愀洀漀甀渀琀 ⴀ 戀愀猀攀唀渀椀琀 ⨀ 焀琀礀⤀Ⰰഀഀ
                amount,਍                　洀⤀㬀ഀഀ
        }਍ഀഀ
        decimal discountUnit = decimal.Round(਍            戀愀猀攀唀渀椀琀 ⴀ 搀椀猀挀漀甀渀琀 ⨀ 戀愀猀攀唀渀椀琀 ⼀ ㄀　　洀Ⰰഀഀ
            2,਍            䴀椀搀瀀漀椀渀琀刀漀甀渀搀椀渀最⸀䄀眀愀礀䘀爀漀洀娀攀爀漀⤀㬀ഀഀ
        if (discountUnit < 0m)਍        笀ഀഀ
            discountUnit = 0m;਍        紀ഀഀ
਍        搀攀挀椀洀愀氀 昀椀渀愀氀唀渀椀琀 㴀 搀椀猀挀漀甀渀琀唀渀椀琀 ⬀ 䌀愀氀挀甀氀愀琀攀䰀椀渀攀吀愀砀⠀搀椀猀挀漀甀渀琀唀渀椀琀Ⰰ 琀愀砀⤀㬀ഀഀ
        decimal before = listed * qty;਍        搀攀挀椀洀愀氀 昀椀渀愀氀䄀洀漀甀渀琀 㴀 昀椀渀愀氀唀渀椀琀 ⨀ 焀琀礀㬀ഀഀ
        decimal discountAmount = Math.Max(0m, before - finalAmount);਍        搀攀挀椀洀愀氀 琀愀砀䄀洀漀甀渀琀 㴀 䌀愀氀挀甀氀愀琀攀䰀椀渀攀吀愀砀⠀搀椀猀挀漀甀渀琀唀渀椀琀Ⰰ 琀愀砀⤀ ⨀ 焀琀礀㬀ഀഀ
        return new LineAmounts(਍            氀椀猀琀攀搀Ⰰഀഀ
            baseUnit,਍            搀椀猀挀漀甀渀琀唀渀椀琀Ⰰഀഀ
            finalUnit,਍            戀攀昀漀爀攀Ⰰഀഀ
            discountAmount,਍            琀愀砀䄀洀漀甀渀琀Ⰰഀഀ
            finalAmount,਍            搀椀猀挀漀甀渀琀⤀㬀ഀഀ
    }਍ഀഀ
    internal static decimal NetFromGross(decimal grossAmount, decimal percent)਍    笀ഀഀ
        if (grossAmount <= 0 || percent <= 0)਍        笀ഀഀ
            return grossAmount < 0 ? 0m : grossAmount;਍        紀ഀഀ
਍        爀攀琀甀爀渀 搀攀挀椀洀愀氀⸀刀漀甀渀搀⠀最爀漀猀猀䄀洀漀甀渀琀 ⨀ ㄀　　洀 ⼀ ⠀㄀　　洀 ⬀ 瀀攀爀挀攀渀琀⤀Ⰰ ㈀Ⰰ 䴀椀搀瀀漀椀渀琀刀漀甀渀搀椀渀最⸀䄀眀愀礀䘀爀漀洀娀攀爀漀⤀㬀ഀഀ
    }਍ഀഀ
    internal static decimal CalculateLineTax(decimal taxableAmount, decimal percent)਍    笀ഀഀ
        if (taxableAmount <= 0 || percent <= 0)਍        笀ഀഀ
            return 0m;਍        紀ഀഀ
਍        爀攀琀甀爀渀 搀攀挀椀洀愀氀⸀刀漀甀渀搀⠀琀愀砀愀戀氀攀䄀洀漀甀渀琀 ⨀ 瀀攀爀挀攀渀琀 ⼀ ㄀　　洀Ⰰ ㈀Ⰰ 䴀椀搀瀀漀椀渀琀刀漀甀渀搀椀渀最⸀䄀眀愀礀䘀爀漀洀娀攀爀漀⤀㬀ഀഀ
    }਍紀ഀഀ
