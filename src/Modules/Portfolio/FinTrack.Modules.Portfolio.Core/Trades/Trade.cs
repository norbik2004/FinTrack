namespace FinTrack.Modules.Portfolio.Core.Trades;

public sealed class Trade
{
    private Trade()
    {
        Symbol = "";
        Note = "";
    }

    public Guid Id { get; private set; }

    public string Symbol { get; private set; }

    public TradeSide Side { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public decimal Fee { get; private set; }

    public DateTimeOffset TradedAt { get; private set; }

    public string Note { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static Trade Create(
        string symbol,
        TradeSide side,
        decimal quantity,
        decimal unitPrice,
        decimal fee,
        DateTimeOffset tradedAt,
        string? note)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity));
        }

        if (unitPrice <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "Cena musi być większa od zera.");
        }

        if (fee < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(fee));
        }

        return new Trade
        {
            Id = Guid.NewGuid(),
            Symbol = symbol.Trim().ToUpperInvariant(),
            Side = side,
            Quantity = quantity,
            UnitPrice = unitPrice,
            Fee = fee,
            TradedAt = tradedAt,
            Note = note?.Trim() ?? "",
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };
    }
}
