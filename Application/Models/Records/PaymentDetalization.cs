namespace Application.Models;

public record PaymentDetalization(Money Electronic, Money Cash, Money Prepaid)
{
    public bool IsAdvanceSettlement(Money total) =>
        total.Rubles > 0 && Prepaid.Rubles >= total.Rubles && Electronic.Rubles == 0 && Cash.Rubles == 0;
}