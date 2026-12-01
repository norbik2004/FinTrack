using FinTrack.Modules.Markets.Core.Listings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinTrack.Modules.Markets.Infrastructure.EF;

internal sealed class DividendPaymentConfiguration : IEntityTypeConfiguration<DividendPayment>
{
    public void Configure(EntityTypeBuilder<DividendPayment> builder)
    {
        builder.ToTable("dividend_payments");
        builder.HasKey(payment => payment.Id);
        builder.HasIndex(payment => new { payment.ListingId, payment.ExDate }).IsUnique();
        builder.Property(payment => payment.Amount).HasPrecision(18, 6);
    }
}

internal sealed class ShareSplitConfiguration : IEntityTypeConfiguration<ShareSplit>
{
    public void Configure(EntityTypeBuilder<ShareSplit> builder)
    {
        builder.ToTable("share_splits");
        builder.HasKey(split => split.Id);
        builder.HasIndex(split => new { split.ListingId, split.SplitDate }).IsUnique();
        builder.Property(split => split.BeforeSplit).HasPrecision(18, 6);
        builder.Property(split => split.AfterSplit).HasPrecision(18, 6);
    }
}

internal sealed class FinancialFactConfiguration : IEntityTypeConfiguration<FinancialFact>
{
    public void Configure(EntityTypeBuilder<FinancialFact> builder)
    {
        builder.ToTable("financial_facts");
        builder.HasKey(fact => fact.Id);
        builder.HasIndex(fact => new { fact.ListingId, fact.Statement, fact.Line, fact.PeriodEnd }).IsUnique();
        builder.Property(fact => fact.Statement).HasMaxLength(64).IsRequired();
        builder.Property(fact => fact.Line).HasMaxLength(128).IsRequired();
        builder.Property(fact => fact.Currency).HasMaxLength(16).IsRequired();
        builder.Property(fact => fact.Amount).HasPrecision(20, 2);
    }
}
