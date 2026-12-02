using FinTrack.Modules.Portfolio.Core.Watchlists;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Modules.Portfolio.Infrastructure.EF;

internal sealed class WatchlistItemConfiguration : IEntityTypeConfiguration<WatchlistItem>
{
    public void Configure(EntityTypeBuilder<WatchlistItem> builder)
    {
        builder.ToTable("watchlist_items");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Symbol).HasMaxLength(32).IsRequired();
        builder.HasIndex(item => item.Symbol).IsUnique();
        builder.Property(item => item.Name).HasMaxLength(256).IsRequired();
        builder.Property(item => item.AddedAtUtc).IsRequired();
    }
}
