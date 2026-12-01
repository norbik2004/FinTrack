namespace FinTrack.Modules.Markets.Core.Listings;

public sealed class DailyBar
{
    private DailyBar()
    {
    }

    public Guid Id { get; private set; }

    public Guid ListingId { get; private set; }

    public DateOnly SessionDate { get; private set; }

    public decimal Open { get; private set; }

    public decimal High { get; private set; }

    public decimal Low { get; private set; }

    public decimal Close { get; private set; }

    public decimal AdjustedClose { get; private set; }

    public long Volume { get; private set; }

    public static DailyBar Create(
        Guid listingId,
        DateOnly sessionDate,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        decimal adjustedClose,
        long volume)
    {
        var bar = new DailyBar
        {
            Id = Guid.NewGuid(),
            ListingId = listingId,
            SessionDate = sessionDate,
        };
        bar.Apply(open, high, low, close, adjustedClose, volume);
        return bar;
    }

    public void Apply(decimal open, decimal high, decimal low, decimal close, decimal adjustedClose, long volume)
    {
        Open = open;
        High = high;
        Low = low;
        Close = close;
        AdjustedClose = adjustedClose;
        Volume = volume;
    }
}
