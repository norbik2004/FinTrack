using FinTrack.Modules.Markets.Application.Markets;
using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Modules.Markets.Api.Controllers;

[Route("markets")]
internal sealed class MarketsController : Controller
{
    private readonly IMarketCatalog _catalog;
    private readonly IMarketSyncStatus _status;
    private readonly IMarketSynchronizer _synchronizer;

    public MarketsController(IMarketCatalog catalog, IMarketSyncStatus status, IMarketSynchronizer synchronizer)
    {
        _catalog = catalog;
        _status = status;
        _synchronizer = synchronizer;
    }

    [HttpGet("/")]
    public async Task<IActionResult> Dashboard(CancellationToken cancellationToken)
    {
        var popular = await _catalog.GetPopularAsync(cancellationToken);
        var count = await _catalog.CountActiveAsync(cancellationToken);
        var model = new DashboardPage(count, _status.IsRunning, _status.Error, popular);
        return View(model);
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, CancellationToken cancellationToken)
    {
        var results = await _catalog.SearchAsync(q, cancellationToken);
        var count = await _catalog.CountActiveAsync(cancellationToken);
        var model = new MarketIndex(
            q?.Trim() ?? "",
            count,
            _status.IsRunning,
            _status.IntegratedCount,
            _status.CompletedAtUtc,
            _status.Error,
            results);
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

        ViewData["Tab"] = NormalizeTab(tab);
        return View(detail);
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
