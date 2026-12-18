namespace Adapter.Lkdr;

internal sealed class ReceiptListDto
{
    public ReceiptDto?[]? Receipts { get; init; }
}

internal sealed class ReceiptDto
{
    public required string Key { get; init; }
    public string? CreatedDate { get; init; }
    public string? KktOwner { get; init; }
    public required decimal TotalSum { get; init; }
}

internal sealed class FiscalDataDto
{
    public required string DateTime { get; init; }
    public string? FiscalDriveNumber { get; init; }
    public long? FiscalDocumentNumber { get; init; }
    public string? User { get; init; }
    public string? RetailPlace { get; init; }
    public required decimal TotalSum { get; init; }
    public int? OperationType { get; init; }
    public required ItemDto[] Items { get; init; }
}

internal sealed class ItemDto
{
    public required string Name { get; init; }
    public required decimal Quantity { get; init; }
    public required decimal Price { get; init; }
    public required decimal Sum { get; init; }
    public int? PaymentType { get; init; }
}
