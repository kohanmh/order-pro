namespace OrderPro.Modules.Customers.Application.Abstractions.Stores;

public sealed class MyStorePostalInquiryOptions
{
    public const string SectionName = "Customers:MyStorePostalInquiry";

    public int InquiryTtlMinutes { get; init; } = 30;
}

public interface IMyStorePostalInquirySettings
{
    TimeSpan InquiryTtl { get; }
}