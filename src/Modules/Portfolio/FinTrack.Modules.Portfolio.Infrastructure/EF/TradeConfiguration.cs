using FinTrack.Modules.Portfolio.Core.Trades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Modules.Portfolio.Infrastructure.EF;

internal sealed class TradeConfiguration : IEntityTypeConfiguration<Trade>
{
    public void Configure(EntityTypeBuilder<Trade> builder)
    {
        builder.ToTable("trades");
        builder.HasKey(trade => trade.Id);
        builder.Property(trade => trade.Symbol).HasMaxLength(32).IsRequired();
        builder.HasIndex(trade => trade.Symbol);
        builder.HasIndex(trade => trade.TradedAt);
        builder.Property(trade => trade.Side).IsRequired();
        builder.Property(trade => trade.Quantity).HasPrecision(18, 6).IsRequired();
        builder.Property(trade => trade.UnitPrice).HasPrecision(18, 6).IsRequired();
        builder.Property(trade => trade.Fee).HasPrecision(18, 6).IsRequired();
        builder.Property(trade => trade.Note).HasMaxLength(512).IsRequired();
        builder.Property(trade => trade.TradedAt).IsRequired();
        builder.Property(trade => trade.CreatedAtUtc).IsRequired();
    }
}
