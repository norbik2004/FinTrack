using FinTrack.Modules.Markets.Core.Listings;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Modules.Markets.Infrastructure.EF;

public sealed class MarketsDbContext : DbContext
{
    public MarketsDbContext(DbContextOptions<MarketsDbContext> options) : base(options)
    {
    }

    public DbSet<Listing> Listings => Set<Listing>();

    public DbSet<DailyBar> DailyBars => Set<DailyBar>();

    public DbSet<DividendPayment> DividendPayments => Set<DividendPayment>();

    public DbSet<ShareSplit> ShareSplits => Set<ShareSplit>();

    public DbSet<FinancialFact> FinancialFacts => Set<FinancialFact>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new ListingConfiguration());
        modelBuilder.ApplyConfiguration(new DailyBarConfiguration());
        modelBuilder.ApplyConfiguration(new DividendPaymentConfiguration());
        modelBuilder.ApplyConfiguration(new ShareSplitConfiguration());
        modelBuilder.ApplyConfiguration(new FinancialFactConfiguration());
    }
}
