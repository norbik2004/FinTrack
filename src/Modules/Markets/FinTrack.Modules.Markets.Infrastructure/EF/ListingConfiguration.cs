using FinTrack.Modules.Markets.Core.Listings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Modules.Markets.Infrastructure.EF;

internal sealed class ListingConfiguration : IEntityTypeConfiguration<Listing>
{
    public void Configure(EntityTypeBuilder<Listing> builder)
    {
        builder.ToTable("listings");
        builder.HasKey(listing => listing.Id);
        builder.Property(listing => listing.Symbol).HasMaxLength(64).IsRequired();
        builder.HasIndex(listing => listing.Symbol).IsUnique();
        builder.Property(listing => listing.Name).HasMaxLength(256).IsRequired();
        builder.Property(listing => listing.Exchange).HasMaxLength(128).IsRequired();
        builder.Property(listing => listing.Currency).HasMaxLength(16).IsRequired();
        builder.Property(listing => listing.QuoteType).HasMaxLength(32).IsRequired();
        builder.Property(listing => listing.IsActive).IsRequired().HasDefaultValue(true);
        builder.HasIndex(listing => listing.IsActive);
        builder.Property(listing => listing.LastPrice).HasPrecision(18, 6);
        builder.Property(listing => listing.PreviousClose).HasPrecision(18, 6);
        builder.Property(listing => listing.MarketCap).HasPrecision(20, 2);
        builder.Property(listing => listing.TrailingPe).HasPrecision(18, 4);
        builder.Property(listing => listing.WeekHigh).HasPrecision(18, 6);
        builder.Property(listing => listing.WeekLow).HasPrecision(18, 6);
        builder.Property(listing => listing.DividendYield).HasPrecision(18, 6);
    }
}
