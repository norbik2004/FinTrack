using FinTrack.Modules.Portfolio.Core.Trades;
using FinTrack.Modules.Portfolio.Core.Watchlists;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Modules.Portfolio.Infrastructure.EF;

public sealed class PortfolioDbContext : DbContext
{
    public PortfolioDbContext(DbContextOptions<PortfolioDbContext> options) : base(options)
    {
    }

    public DbSet<Trade> Trades => Set<Trade>();

    public DbSet<WatchlistItem> WatchlistItems => Set<WatchlistItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new TradeConfiguration());
        modelBuilder.ApplyConfiguration(new WatchlistItemConfiguration());
    }
}
