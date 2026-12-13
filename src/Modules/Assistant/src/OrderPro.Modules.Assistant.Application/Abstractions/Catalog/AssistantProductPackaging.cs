namespace OrderPro.Modules.Assistant.Application.Abstractions.Catalog;

public sealed record AssistantProductPackaging(
    Guid ProductId,
    string Name,
    int PiecesPerCarton,
    int PackSize,
    int MinOrderQuantity = 1,
    int MaxOrderQuantity = int.MaxValue,
    int PiecesPerBox = 0,
    int PiecesPerPackage = 0);
