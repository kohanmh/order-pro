namespace OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;

public sealed class MyStorePostalInquiryOptions
{
    public const string SectionName = "Customers:MyStorePostalInquiry";

    public int InquiryTtlMinutes { get; init; } = 30;
}
