using FinTrack.Modules.Markets.Core.Listings;

namespace FinTrack.Modules.Markets.Application.Markets;

public interface ISymbolCatalogSource
{
    IAsyncEnumerable<IReadOnlyList<SymbolCatalogEntry>> ReadPagesAsync(CancellationToken cancellationToken);
}
