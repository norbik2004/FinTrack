namespace FinTrack.Modules.Portfolio.Core.Watchlists;

public sealed class WatchlistItem
{
    private WatchlistItem()
    {
        Symbol = "";
        Name = "";
    }

    public Guid Id { get; private set; }

    public string Symbol { get; private set; }

    public string Name { get; private set; }

    public DateTimeOffset AddedAtUtc { get; private set; }

    public static WatchlistItem Create(string symbol, string? name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        var normalized = symbol.Trim().ToUpperInvariant();
        return new WatchlistItem
        {
            Id = Guid.NewGuid(),
            Symbol = normalized,
            Name = string.IsNullOrWhiteSpace(name) ? normalized : name.Trim(),
            AddedAtUtc = DateTimeOffset.UtcNow,
        };
    }

    public void Rename(string? name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            Name = name.Trim();
        }
    }
}
