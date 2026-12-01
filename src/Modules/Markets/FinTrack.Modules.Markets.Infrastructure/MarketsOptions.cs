namespace FinTrack.Modules.Markets.Infrastructure;

public sealed class MarketsOptions
{
    public const string SectionName = "Markets";

    public int HistoryYears { get; set; } = 1;
}
