using FinTrack.Modules.Markets.Core.Listings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Modules.Markets.Infrastructure.EF;

internal sealed class DailyBarConfiguration : IEntityTypeConfiguration<DailyBar>
{
    public void Configure(EntityTypeBuilder<DailyBar> builder)
    {
        builder.ToTable("daily_bars");
        builder.HasKey(bar => bar.Id);
        builder.HasIndex(bar => new { bar.ListingId, bar.SessionDate }).IsUnique();
        builder.Property(bar => bar.Open).HasPrecision(18, 6);
        builder.Property(bar => bar.High).HasPrecision(18, 6);
        builder.Property(bar => bar.Low).HasPrecision(18, 6);
        builder.Property(bar => bar.Close).HasPrecision(18, 6);
        builder.Property(bar => bar.AdjustedClose).HasPrecision(18, 6);
    }
}
