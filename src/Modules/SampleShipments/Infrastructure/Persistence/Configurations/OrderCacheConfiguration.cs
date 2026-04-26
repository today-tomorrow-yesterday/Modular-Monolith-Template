using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Modules.SampleShipments.Domain.OrderCache;

namespace Modules.SampleShipments.Infrastructure.Persistence.Configurations;

internal sealed class OrderCacheConfiguration : IEntityTypeConfiguration<OrderCache>
{
    public void Configure(EntityTypeBuilder<OrderCache> builder)
    {
        builder.ToTable("order_cache", Schemas.Cache);

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.RefOrderId)
            .HasColumnName("ref_order_id")
            .IsRequired();

        builder.Property(e => e.CustomerId)
            .HasColumnName("customer_id")
            .IsRequired();

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasMaxLength(50)
            .IsRequired();

        // [SensitiveData] fields — encryption applied automatically by ModuleDbContext. No HasConversion here.
        builder.Property(e => e.ShipToName)
            .HasColumnName("ship_to_name")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(e => e.ShipToAddressLine1)
            .HasColumnName("ship_to_address_line1")
            .HasMaxLength(300)
            .IsRequired();

        builder.Property(e => e.ShipToAddressLine2)
            .HasColumnName("ship_to_address_line2")
            .HasMaxLength(300);

        builder.Property(e => e.ShipToCity)
            .HasColumnName("ship_to_city")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(e => e.ShipToState)
            .HasColumnName("ship_to_state")
            .HasMaxLength(2)
            .IsRequired();

        builder.Property(e => e.ShipToPostalCode)
            .HasColumnName("ship_to_postal_code")
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(e => e.ShipToCountry)
            .HasColumnName("ship_to_country")
            .HasMaxLength(2)
            .IsRequired();

        builder.Property(e => e.OrderedAtUtc)
            .HasColumnName("ordered_at_utc")
            .IsRequired();

        builder.Property(e => e.LastSyncedAtUtc)
            .HasColumnName("last_synced_at_utc")
            .IsRequired();

        builder.HasIndex(e => e.RefOrderId)
            .IsUnique()
            .HasDatabaseName("ix_order_cache_ref_order_id");
    }
}
