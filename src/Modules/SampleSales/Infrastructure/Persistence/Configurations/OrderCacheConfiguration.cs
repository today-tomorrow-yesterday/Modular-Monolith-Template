using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Modules.SampleSales.Domain.OrdersCache;

namespace Modules.SampleSales.Infrastructure.Persistence.Configurations;

internal sealed class OrderCacheConfiguration : IEntityTypeConfiguration<OrderCache>
{
    public void Configure(EntityTypeBuilder<OrderCache> builder)
    {
        builder.ToTable("orders_cache", "cache");

        builder.HasKey(o => o.Id);

        builder.Property(o => o.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(o => o.RefOrderId)
            .HasColumnName("ref_order_id")
            .IsRequired();

        builder.Property(o => o.RefCustomerId)
            .HasColumnName("ref_customer_id")
            .IsRequired();

        builder.Property(o => o.TotalPrice)
            .HasColumnName("total_price")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(o => o.Currency)
            .HasColumnName("currency")
            .HasMaxLength(3)
            .IsRequired();

        builder.Property(o => o.Status)
            .HasColumnName("status")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(o => o.OrderedAtUtc)
            .HasColumnName("ordered_at_utc")
            .IsRequired();

        builder.Property(o => o.LastSyncedAtUtc)
            .HasColumnName("last_synced_at_utc")
            .IsRequired();

        builder.HasIndex(o => o.RefOrderId)
            .IsUnique()
            .HasDatabaseName("ix_orders_cache_ref_order_id");

        builder.HasIndex(o => o.RefCustomerId)
            .HasDatabaseName("ix_orders_cache_ref_customer_id");
    }
}
