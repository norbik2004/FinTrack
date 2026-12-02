using FinTrack.Modules.Portfolio.Api.Export;
using FinTrack.Modules.Portfolio.Application.Portfolio;
using FinTrack.Modules.Portfolio.Core.Exceptions;
using FinTrack.Modules.Portfolio.Core.Trades;
using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Modules.Portfolio.Api.Controllers;

[Route("portfolio")]
internal sealed class PortfolioController : Controller
{
    private readonly IPortfolioService _portfolio;

    public PortfolioController(IPortfolioService portfolio)
    {
        _portfolio = portfolio;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = await _portfolio.GetOverviewAsync(cancellationToken);
        return View(model);
    }

    [HttpGet("export")]
    public async Task<IActionResult> ExportHoldings(string format = "csv", CancellationToken cancellationToken = default)
    {
        var overview = await _portfolio.GetOverviewAsync(cancellationToken);
        var headers = new[]
        {
            "Symbol", "Nazwa", "Ilosc", "Sredni koszt", "Koszt", "Cena", "Wartosc", "P/L", "P/L %", "Waluta",
        };
        var rows = overview.Holdings.Select(row => (IReadOnlyList<string>)
        [
            row.Symbol,
            row.Name,
            TabularExport.Format(row.Quantity),
            TabularExport.Format(row.AverageCost),
            TabularExport.Format(row.CostBasis),
            TabularExport.Format(row.LastPrice),
            TabularExport.Format(row.MarketValue),
            TabularExport.Format(row.UnrealizedPl),
            TabularExport.Format(row.UnrealizedPlPercent),
            row.Currency,
        ]);

        return ExportFile("portfel", "Portfel", format, headers, rows);
    }

    [HttpGet("trades")]
    public async Task<IActionResult> Trades(string? symbol, int page = 1, CancellationToken cancellationToken = default)
    {
        var model = await _portfolio.GetTradesAsync(symbol, page, cancellationToken);
        return View(model);
    }

    [HttpGet("trades/export")]
    public async Task<IActionResult> ExportTrades(string? symbol, string format = "csv", CancellationToken cancellationToken = default)
    {
        var trades = await _portfolio.GetAllTradesAsync(symbol, cancellationToken);
        var headers = new[]
        {
            "Data", "Symbol", "Strona", "Ilosc", "Cena", "Prowizja", "Wartosc", "Notatka",
        };
        var rows = trades.Select(trade => (IReadOnlyList<string>)
        [
            trade.TradedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
            trade.Symbol,
            trade.Side == TradeSide.Buy ? "Kupno" : "Sprzedaz",
            TabularExport.Format(trade.Quantity),
            TabularExport.Format(trade.UnitPrice),
            TabularExport.Format(trade.Fee),
            TabularExport.Format(trade.Notional),
            trade.Note,
        ]);

        var suffix = string.IsNullOrWhiteSpace(symbol) ? "transakcje" : $"transakcje-{symbol.Trim().ToUpperInvariant()}";
        return ExportFile(suffix, "Transakcje", format, headers, rows);
    }

    [HttpPost("trades")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTrade(
        string symbol,
        string side,
        string quantity,
        string unitPrice,
        string fee,
        DateTime tradedAt,
        string? note,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!AmountParser.TryParse(quantity, out var parsedQuantity) || parsedQuantity <= 0)
            {
                throw new PortfolioException("Podaj poprawną ilość większą od zera.");
            }

            if (!AmountParser.TryParse(unitPrice, out var parsedPrice) || parsedPrice <= 0)
            {
                throw new PortfolioException(
                    "Cena musi być większa od zera — poczekaj na zaciągnięcie ceny z daty albo wpisz ją ręcznie.");
            }

            if (!AmountParser.TryParse(string.IsNullOrWhiteSpace(fee) ? "0" : fee, out var parsedFee) || parsedFee < 0)
            {
                throw new PortfolioException("Podaj poprawną prowizję.");
            }

            var tradeSide = ParseSide(side);
            var when = tradedAt.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(tradedAt, DateTimeKind.Local)
                : tradedAt;

            await _portfolio.AddTradeAsync(
                symbol,
                tradeSide,
                parsedQuantity,
                parsedPrice,
                parsedFee,
                new DateTimeOffset(when),
                note,
                cancellationToken);

            TempData["Success"] = "Dodano transakcję.";
        }
        catch (Exception exception) when (exception is PortfolioException or ArgumentException)
        {
            TempData["Error"] = exception.Message;
        }

        return RedirectToAction(nameof(Trades), new { symbol });
    }

    [HttpPost("trades/{id:guid}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTrade(Guid id, string? symbol, CancellationToken cancellationToken)
    {
        try
        {
            await _portfolio.DeleteTradeAsync(id, cancellationToken);
            TempData["Success"] = "Usunięto transakcję.";
        }
        catch (PortfolioException exception)
        {
            TempData["Error"] = exception.Message;
        }

        return RedirectToAction(nameof(Trades), new { symbol });
    }

    [HttpGet("watchlist")]
    public async Task<IActionResult> Watchlist(CancellationToken cancellationToken)
    {
        var model = await _portfolio.GetWatchlistAsync(cancellationToken);
        return View(model);
    }

    [HttpGet("watchlist/suggest")]
    public async Task<IActionResult> WatchlistSuggest(CancellationToken cancellationToken)
    {
        var items = await _portfolio.GetWatchlistSuggestionsAsync(cancellationToken);
        return Json(items);
    }

    [HttpGet("watchlist/export")]
    public async Task<IActionResult> ExportWatchlist(string format = "csv", CancellationToken cancellationToken = default)
    {
        var watchlist = await _portfolio.GetWatchlistAsync(cancellationToken);
        var headers = new[] { "Symbol", "Nazwa", "Cena", "Zmiana %", "Waluta" };
        var rows = watchlist.Items.Select(item => (IReadOnlyList<string>)
        [
            item.Symbol,
            item.Name,
            TabularExport.Format(item.LastPrice),
            TabularExport.Format(item.ChangePercent),
            item.Currency,
        ]);

        return ExportFile("obserwowane", "Obserwowane", format, headers, rows);
    }

    [HttpPost("watchlist")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddWatchlist(string symbol, string? name, CancellationToken cancellationToken)
    {
        try
        {
            await _portfolio.AddWatchlistAsync(symbol, name, cancellationToken);
            TempData["Success"] = "Dodano do obserwowanych.";
        }
        catch (Exception exception) when (exception is PortfolioException or ArgumentException)
        {
            TempData["Error"] = exception.Message;
        }

        return RedirectToAction(nameof(Watchlist));
    }

    [HttpPost("watchlist/{id:guid}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveWatchlist(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await _portfolio.RemoveWatchlistAsync(id, cancellationToken);
            TempData["Success"] = "Usunięto z obserwowanych.";
        }
        catch (PortfolioException exception)
        {
            TempData["Error"] = exception.Message;
        }

        return RedirectToAction(nameof(Watchlist));
    }

    private static TradeSide ParseSide(string? side)
    {
        return side?.Trim().ToLowerInvariant() switch
        {
            "sell" => TradeSide.Sell,
            _ => TradeSide.Buy,
        };
    }

    private FileContentResult ExportFile(
        string fileStem,
        string sheetName,
        string? format,
        IReadOnlyList<string> headers,
        IEnumerable<IReadOnlyList<string>> rows)
    {
        var normalized = format?.Trim().ToLowerInvariant();
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmm");
        if (normalized is "xlsx" or "excel")
        {
            var bytes = TabularExport.ToExcel(sheetName, headers, rows);
            return File(
                bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"{fileStem}-{stamp}.xlsx");
        }

        var csv = TabularExport.ToCsv(headers, rows);
        return File(csv, "text/csv; charset=utf-8", $"{fileStem}-{stamp}.csv");
    }
}
