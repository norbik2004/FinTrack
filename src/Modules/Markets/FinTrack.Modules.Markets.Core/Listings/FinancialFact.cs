namespace FinTrack.Modules.Markets.Core.Listings;

public sealed class FinancialFact
{
    private FinancialFact()
    {
        Statement = "";
        Line = "";
        Currency = "";
    }

    public Guid Id { get; private set; }

    public Guid ListingId { get; private set; }

    public string Statement { get; private set; }

    public string Line { get; private set; }

    public DateOnly PeriodEnd { get; private set; }

    public decimal? Amount { get; private set; }

    public string Currency { get; private set; }

    public static FinancialFact Create(
        Guid listingId,
        string statement,
        string line,
        DateOnly periodEnd,
        decimal? amount,
        string currency)
    {
        return new FinancialFact
        {
            Id = Guid.NewGuid(),
            ListingId = listingId,
            Statement = statement.Length > 64 ? statement[..64] : statement,
            Line = line.Length > 128 ? line[..128] : line,
            PeriodEnd = periodEnd,
            Amount = amount,
            Currency = currency.Length > 16 ? currency[..16] : currency,
        };
    }
}
