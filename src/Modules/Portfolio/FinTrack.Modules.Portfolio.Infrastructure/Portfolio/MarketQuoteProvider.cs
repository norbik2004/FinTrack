using FinTrack.Modules.Markets.Application.Markets;
using FinTrack.Modules.Portfolio.Application.Portfolio;

namespace FinTrack.Modules.Portfolio.Infrastructure.Portfolio;

internal sealed class MarketQuoteProvider : ISymbolQuoteProvider
{
    private readonly IMarketCatalog _catalog;

    public MarketQuoteProvider(IMarketCatalog catalog)
    {
        _catalog = catalog;
    }

    public async Task<IReadOnlyDictionary<string, SymbolQuote>> GetQuotesAsync(
        IEnumerable<string> symbols,
        CancellationToken cancellationToken)
    {
        var quotes = await _catalog.GetQuotesAsync(symbols, cancellationToken);
        return quotes.ToDictionary(
            pair => pair.Key,
            pair => new SymbolQuote(
                pair.Value.Symbol,
                pair.Value.Name,
                pair.Value.LastPrice,
                pair.Value.PreviousClose,
                pair.Value.Currency),
            StringComparer.OrdinalIgnoreCase);
    }
}
