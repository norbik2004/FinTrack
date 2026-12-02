using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using FinTrack.Modules.Markets.Core.Listings;
using FinTrack.Modules.Markets.Application.Markets;
using Microsoft.Extensions.Logging;

namespace FinTrack.Modules.Markets.Infrastructure.YahooFinance;

internal sealed class YahooSymbolCatalogSource : ISymbolCatalogSource
{
    private const int PageSize = 250;

    private static readonly string[] QuoteTypes = ["EQUITY", "ETF"];

    private static readonly string[] Regions =
    [
        "ae", "ar", "at", "au", "be", "br", "ca", "ch", "cl", "cn", "co", "cz", "de", "dk", "ee", "eg",
        "es", "fi", "fr", "gb", "gr", "hk", "hu", "id", "ie", "il", "in", "is", "it", "jp", "kr", "kw",
        "lk", "lt", "lv", "mx", "my", "nl", "no", "nz", "ph", "pk", "pl", "pt", "qa", "ro", "sa", "se",
        "sg", "th", "tr", "tw", "us", "ve", "vn", "za",
    ];

    private readonly HttpClient _http;
    private readonly ILogger<YahooSymbolCatalogSource> _logger;
    private readonly SemaphoreSlim _sessionGate = new(1, 1);
    private string? _crumb;

    public YahooSymbolCatalogSource(ILogger<YahooSymbolCatalogSource> logger)
    {
        _logger = logger;
        _http = new HttpClient(new SocketsHttpHandler
        {
            CookieContainer = new CookieContainer(),
            UseCookies = true,
            AutomaticDecompression = DecompressionMethods.All,
        })
        {
            Timeout = TimeSpan.FromSeconds(40),
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/122.0.0.0 Safari/537.36");
    }

    public async IAsyncEnumerable<IReadOnlyList<SymbolCatalogEntry>> ReadPagesAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await EnsureSessionAsync(cancellationToken);
        var failures = new List<string>();
        var pagesReturned = 0;

        foreach (var quoteType in QuoteTypes)
        {
            foreach (var region in Regions)
            {
                var offset = 0;
                while (true)
                {
                    SymbolPage page;
                    try
                    {
                        page = await ReadPageAsync(quoteType, region, offset, cancellationToken);
                    }
                    catch (Exception exception) when (exception is not OperationCanceledException)
                    {
                        var reason = SanitizeError(exception.Message);
                        failures.Add($"{quoteType}/{region}: {reason}");
                        _logger.LogWarning(exception, "Nie pobrano katalogu {QuoteType}/{Region}", quoteType, region);
                        break;
                    }

                    if (page.Symbols.Count == 0)
                    {
                        break;
                    }

                    pagesReturned++;
                    yield return page.Symbols;
                    offset += page.Symbols.Count;
                    if (offset >= page.Total)
                    {
                        _logger.LogInformation("Katalog {QuoteType}/{Region}: {Total}", quoteType, region, page.Total);
                        break;
                    }

                    await Task.Delay(TimeSpan.FromMilliseconds(150), cancellationToken);
                }
            }
        }

        if (failures.Count > 0)
        {
            var summary = string.Join(" | ", failures.Take(4));
            if (pagesReturned == 0)
            {
                throw new InvalidOperationException(summary);
            }

            // Częściowe timeouty Yahoo (np. ETF/de HTTP 504) nie przerywają całej integracji.
            _logger.LogWarning("Katalog Yahoo częściowo niekompletny: {Summary}", summary);
        }
    }

    private async Task<SymbolPage> ReadPageAsync(string quoteType, string region, int offset, CancellationToken cancellationToken)
    {
        var crumb = Uri.EscapeDataString(_crumb ?? "");
        var uri = $"https://query1.finance.yahoo.com/v1/finance/screener?crumb={crumb}&lang=en-US&region=US&formatted=false&corsDomain=finance.yahoo.com";
        var payload = new
        {
            offset,
            size = PageSize,
            sortField = "ticker",
            sortType = "ASC",
            quoteType,
            query = new
            {
                @operator = "EQ",
                operands = new object[] { "region", region },
            },
            userId = "",
            userIdType = "guid",
        };

        using var response = await _http.PostAsJsonAsync(uri, payload, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(FormatHttpError(response.StatusCode, body));
        }

        using var document = JsonDocument.Parse(body);
        var finance = document.RootElement.GetProperty("finance");
        if (finance.TryGetProperty("error", out var error) && error.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined)
        {
            throw new InvalidOperationException(Trim(error.ToString(), 240));
        }

        var result = finance.GetProperty("result");
        if (result.ValueKind == JsonValueKind.Null)
        {
            return new SymbolPage([], 0);
        }

        var node = result.ValueKind == JsonValueKind.Array ? result[0] : result;
        var total = node.TryGetProperty("total", out var totalElement) ? totalElement.GetInt32() : 0;
        if (!node.TryGetProperty("quotes", out var quotes) || quotes.ValueKind != JsonValueKind.Array)
        {
            return new SymbolPage([], total);
        }

        var symbols = new List<SymbolCatalogEntry>();
        foreach (var quote in quotes.EnumerateArray())
        {
            var symbol = ReadString(quote, "symbol");
            if (string.IsNullOrWhiteSpace(symbol) || symbol.Length > 64)
            {
                continue;
            }

            var name = ReadString(quote, "longName") ?? ReadString(quote, "shortName") ?? symbol;
            var exchange = ReadString(quote, "exchDisp") ?? ReadString(quote, "exchange") ?? region;
            var type = ReadString(quote, "quoteType") ?? quoteType;
            symbols.Add(new SymbolCatalogEntry(symbol.ToUpperInvariant(), Trim(name, 256), Trim(exchange, 128), Trim(type, 32)));
        }

        return new SymbolPage(symbols, total);
    }

    private async Task EnsureSessionAsync(CancellationToken cancellationToken)
    {
        if (_crumb is not null)
        {
            return;
        }

        await _sessionGate.WaitAsync(cancellationToken);
        try
        {
            if (_crumb is not null)
            {
                return;
            }

            using var warmup = await _http.GetAsync("https://fc.yahoo.com", cancellationToken);
            var crumb = (await _http.GetStringAsync("https://query1.finance.yahoo.com/v1/test/getcrumb", cancellationToken)).Trim();
            if (string.IsNullOrWhiteSpace(crumb) || crumb.Contains('<', StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Yahoo nie zwróciło sesji do katalogu symboli.");
            }

            _crumb = crumb;
        }
        finally
        {
            _sessionGate.Release();
        }
    }

    private static string? ReadString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        var text = value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static string Trim(string value, int maxLength)
    {
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static string FormatHttpError(HttpStatusCode statusCode, string body)
    {
        var code = (int)statusCode;
        var reason = statusCode switch
        {
            HttpStatusCode.GatewayTimeout => "Gateway Timeout",
            HttpStatusCode.RequestTimeout => "Request Timeout",
            HttpStatusCode.TooManyRequests => "Too Many Requests",
            HttpStatusCode.BadGateway => "Bad Gateway",
            HttpStatusCode.ServiceUnavailable => "Service Unavailable",
            _ => statusCode.ToString(),
        };

        var detail = SanitizeError(body);
        if (string.IsNullOrWhiteSpace(detail) || detail.StartsWith('<') || detail.Contains("<html", StringComparison.OrdinalIgnoreCase))
        {
            return $"HTTP {code} {reason}";
        }

        return $"HTTP {code} {reason}: {Trim(detail, 120)}";
    }

    private static string SanitizeError(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        var text = value.Trim();
        if (text.Contains('<', StringComparison.Ordinal) || text.Contains("DOCTYPE", StringComparison.OrdinalIgnoreCase))
        {
            return "";
        }

        text = text.Replace('\r', ' ').Replace('\n', ' ');
        while (text.Contains("  ", StringComparison.Ordinal))
        {
            text = text.Replace("  ", " ", StringComparison.Ordinal);
        }

        return Trim(text, 160);
    }

    private sealed record SymbolPage(IReadOnlyList<SymbolCatalogEntry> Symbols, int Total);
}
