namespace FinTrack.Modules.Markets.Core.Listings;

public sealed class DividendPayment
{
    private DividendPayment()
    {
    }

    public Guid Id { get; private set; }

    public Guid ListingId { get; private set; }

    public DateOnly ExDate { get; private set; }

    public decimal Amount { get; private set; }

    public static DividendPayment Create(Guid listingId, DateOnly exDate, decimal amount)
    {
        return new DividendPayment
        {
            Id = Guid.NewGuid(),
            ListingId = listingId,
            ExDate = exDate,
            Amount = amount,
        };
    }
}
