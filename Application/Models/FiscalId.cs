namespace Application.Models;

public readonly record struct FiscalId
{
    public string FiscalDriveNumber { get; }
    public long FiscalDocumentNumber { get; }

    public FiscalId(string fiscalDriveNumber, long fiscalDocumentNumber)
    {
        if (string.IsNullOrWhiteSpace(fiscalDriveNumber))
            throw new ArgumentException("Missing fiscal drive number.", nameof(fiscalDriveNumber));
        if (fiscalDocumentNumber <= 0)
            throw new ArgumentOutOfRangeException(nameof(fiscalDocumentNumber), "Fiscal doc number must be positive.");

        FiscalDriveNumber = fiscalDriveNumber.Trim();
        FiscalDocumentNumber = fiscalDocumentNumber;
    }

    public bool IsValid => !string.IsNullOrWhiteSpace(FiscalDriveNumber) && FiscalDocumentNumber > 0;
    public override string ToString() => $"{FiscalDriveNumber}:{FiscalDocumentNumber}";
}
