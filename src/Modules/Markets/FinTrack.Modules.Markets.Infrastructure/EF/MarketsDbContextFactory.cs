using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FinTrack.Modules.Markets.Infrastructure.EF;

public sealed class MarketsDbContextFactory : IDesignTimeDbContextFactory<MarketsDbContext>
{
    public MarketsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<MarketsDbContext>()
            .UseSqlite("Data Source=markets.design.db")
            .Options;

        return new MarketsDbContext(options);
    }
}
