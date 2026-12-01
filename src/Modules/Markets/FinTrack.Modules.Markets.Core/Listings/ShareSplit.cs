namespace FinTrack.Modules.Markets.Core.Listings;

public sealed class ShareSplit
{
    private ShareSplit()
    {
    }

    public Guid Id { get; private set; }

    public Guid ListingId { get; private set; }

    public DateOnly SplitDate { get; private set; }

    public decimal BeforeSplit { get; private set; }

    public decimal AfterSplit { get; private set; }

    public static ShareSplit Create(Guid listingId, DateOnly splitDate, decimal beforeSplit, decimal afterSplit)
    {
        return new ShareSplit
        {
            Id = Guid.NewGuid(),
            ListingId = listingId,
            SplitDate = splitDate,
            BeforeSplit = beforeSplit,
            AfterSplit = afterSplit,
        };
    }
}
