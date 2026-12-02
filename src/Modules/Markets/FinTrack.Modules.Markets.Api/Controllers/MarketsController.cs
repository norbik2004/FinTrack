using FinTrack.Modules.Markets.Application.Markets;
using FinTrack.Modules.Portfolio.Application.Portfolio;
using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Modules.Markets.Api.Controllers;

[Route("markets")]
internal sealed class MarketsController : Controller
{
    private readonly IMarketCatalog _catalog;
    private readonly IMarketSyncStatus _status;
    private readonly IMarketSynchronizer _synchronizer;
    private readonly IPortfolioSummaryReader _portfolio;

    public MarketsController(
        IMarketCatalog catalog,
        IMarketSyncStatus status,
        IMarketSynchronizer synchronizer,
        IPortfolioSummaryReader portfolio)
    {
        _catalog = catalog;
        _status = status;
        _synchronizer = synchronizer;
        _portfolio = portfolio;
    }

    [HttpGet("/")]
    public async Task<IActionResult> Dashboard(CancellationToken cancellationToken)
    {
        var popular = await _catalog.GetPopularAsync(cancellationToken);
        var count = await _catalog.CountActiveAsync(cancellationToken);
        var summary = await _portfolio.GetSummaryAsync(cancellationToken);
        var portfolio = new DashboardPortfolioSection(
            summary.CostBasis,
            summary.MarketValue,
            summary.UnrealizedPl,
            summary.UnrealizedPlPercent,
            summary.PositionCount,
            summary.WatchlistCount,
            summary.TopHoldings
                .Select(item => new DashboardSnapshotItem(item.Symbol, item.Name, item.LastPrice, item.UnrealizedPlPercent))
                .ToArray(),
            summary.WatchlistPreview
                .Select(item => new DashboardSnapshotItem(item.Symbol, item.Name, item.LastPrice, item.ChangePercent))
                .ToArray());
        var model = new DashboardPage(count, _status.IsRunning, _status.Error, popular, portfolio);
        return View(model);
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, CancellationToken cancellationToken)
    {
        var query = q?.Trim() ?? "";
        var results = await _catalog.SearchAsync(query, cancellationToken);
        var count = await _catalog.CountActiveAsync(cancellationToken);
        IReadOnlyList<ShowcaseCard> showcase = [];

        if (string.IsNullOrWhiteSpace(query))
        {
            showcase = await EnsureShowcaseAsync(cancellationToken);
        }

        var model = new MarketIndex(
            query,
            count,
            _status.IsRunning,
            _status.IntegratedCount,
            _status.CompletedAtUtc,
            _status.Error,
            results,
            showcase);
        return View(model);
    }

    [HttpGet("suggest")]
    public async Task<IActionResult> Suggest(string? q, CancellationToken cancellationToken)
    {
        var items = await _catalog.SuggestAsync(q, cancellationToken);
        return Json(items);
    }

    [HttpGet("{symbol}")]
    public async Task<IActionResult> Detail(string symbol, string? tab, string? range, int? year, int page = 1, CancellationToken cancellationToken = default)
    {
        var detail = await _catalog.GetDetailAsync(symbol, range, year, page, cancellationToken);
        if (detail is null)
        {
            return NotFound();
        }

        var selectedTab = NormalizeTab(tab);
        var needsPrices = !detail.PricesLoaded || detail.Chart is null;
        var needsDividends = selectedTab == "dividends" && !detail.DividendsLoaded;
        var needsDividendYields = selectedTab == "dividends"
            && detail.Dividends.Count > 0
            && detail.Dividends.Any(payment => payment.SharePrice is null);
        var needsSplits = selectedTab == "splits" && !detail.SplitsLoaded;

        if (needsPrices || needsDividends || needsDividendYields || needsSplits)
        {
            try
            {
                if (needsPrices)
                {
                    await _synchronizer.LoadPricesAsync(symbol, cancellationToken);
                }

                if (needsDividends)
                {
                    await _synchronizer.LoadDividendsAsync(symbol, cancellationToken);
                }
                else if (needsDividendYields)
                {
                    await _synchronizer.EnsureDividendPriceHistoryAsync(symbol, cancellationToken);
                }

                if (needsSplits)
                {
                    await _synchronizer.LoadSplitsAsync(symbol, cancellationToken);
                }

                detail = await _catalog.GetDetailAsync(symbol, range, year, page, cancellationToken);
                if (detail is null)
                {
                    return NotFound();
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                TempData["Error"] = exception.Message;
            }
        }

        ViewData["Tab"] = selectedTab;
        return View(detail);
    }

    private async Task<IReadOnlyList<ShowcaseCard>> EnsureShowcaseAsync(CancellationToken cancellationToken)
    {
        var showcase = await _catalog.GetShowcaseAsync(cancellationToken);
        var needsLoad = showcase.Any(card => !card.InCatalog || card.Chart is null);
        if (needsLoad)
        {
            await _synchronizer.EnsureShowcaseAsync(cancellationToken);
            showcase = await _catalog.GetShowcaseAsync(cancellationToken);
        }

        return showcase;
    }

    [HttpGet("{symbol}/close")]
    public async Task<IActionResult> CloseOn(string symbol, DateOnly date, CancellationToken cancellationToken)
    {
        try
        {
            var close = await _synchronizer.ResolveCloseOnDateAsync(symbol, date, cancellationToken);
            if (close is null)
            {
                return NotFound(new { message = $"Brak ceny zamknięcia dla {symbol} w okolicach {date:yyyy-MM-dd}." });
            }

            return Json(new
            {
                symbol = close.Symbol,
                sessionDate = close.SessionDate.ToString("yyyy-MM-dd"),
                close = close.Close,
            });
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return BadRequest(new { message = exception.Message });
        }
    }

    [HttpPost("{symbol}/profile")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> LoadProfile(string symbol, CancellationToken cancellationToken)
    {
        return LoadDataset(symbol, "overview", null, _synchronizer.LoadProfileAsync, cancellationToken);
    }

    [HttpPost("{symbol}/prices")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> LoadPrices(string symbol, string? tab, string? range, CancellationToken cancellationToken)
    {
        return LoadDataset(symbol, Destination(tab, "chart"), range, _synchronizer.LoadPricesAsync, cancellationToken);
    }

    [HttpPost("{symbol}/prices/earlier")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LoadEarlierPrices(string symbol, CancellationToken cancellationToken)
    {
        int? year = null;
        try
        {
            var oldest = await _synchronizer.LoadEarlierPricesAsync(symbol, cancellationToken);
            year = oldest?.Year;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            TempData["Error"] = exception.Message;
        }

        return Redirect(DetailUrl(symbol, "chart", null, year, 1));
    }

    [HttpPost("{symbol}/dividends")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> LoadDividends(string symbol, CancellationToken cancellationToken)
    {
        return LoadDataset(symbol, "dividends", null, _synchronizer.LoadDividendsAsync, cancellationToken);
    }

    [HttpPost("{symbol}/splits")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> LoadSplits(string symbol, CancellationToken cancellationToken)
    {
        return LoadDataset(symbol, "splits", null, _synchronizer.LoadSplitsAsync, cancellationToken);
    }

    [HttpPost("{symbol}/financials")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> LoadFinancials(string symbol, CancellationToken cancellationToken)
    {
        return LoadDataset(symbol, "financials", null, _synchronizer.LoadFinancialsAsync, cancellationToken);
    }

    private Task<IActionResult> LoadDataset(
        string symbol,
        string tab,
        string? range,
        Func<string, CancellationToken, Task> load,
        CancellationToken cancellationToken)
    {
        return LoadDataset(symbol, tab, range, null, load, cancellationToken);
    }

    private async Task<IActionResult> LoadDataset(
        string symbol,
        string tab,
        string? range,
        int? year,
        Func<string, CancellationToken, Task> load,
        CancellationToken cancellationToken)
    {
        try
        {
            await load(symbol, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            TempData["Error"] = exception.Message;
        }

        return Redirect(DetailUrl(symbol, tab, range, year, 1));
    }

    private static string Destination(string? tab, string fallback)
    {
        var normalized = NormalizeTab(tab);
        return normalized is "overview" or "chart" ? normalized : fallback;
    }

    private static string DetailUrl(string symbol, string tab, string? range, int? year, int page)
    {
        var url = $"/markets/{symbol.Trim().ToUpperInvariant()}?tab={tab}";
        if (tab == "overview")
        {
            url += $"&range={NormalizeRange(range)}";
        }

        if (tab == "chart")
        {
            if (year is int selected)
            {
                url += $"&year={selected}";
            }

            if (page > 1)
            {
                url += $"&page={page}";
            }
        }

        return url;
    }

    private static string NormalizeRange(string? range)
    {
        return range switch
        {
            "1m" or "3m" or "6m" or "1y" or "all" => range,
            _ => "6m",
        };
    }

    private static string NormalizeTab(string? tab)
    {
        return tab switch
        {
            "chart" or "dividends" or "splits" or "financials" => tab,
            _ => "overview",
        };
    }
}
