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
        // HasMaxLength is intentionally omitted: AES-256-GCM ciphertext is ~40-60 bytes longer than plaintext,
        // so column length must accommodate the encrypted value, not the domain plaintext length.
        builder.Property(e => e.ShipToName)
            .HasColumnName("ship_to_name")
            .IsRequired();

        builder.Property(e => e.ShipToAddressLine1)
            .HasColumnName("ship_to_address_line1")
            .IsRequired();

        builder.Property(e => e.ShipToAddressLine2)
            .HasColumnName("ship_to_address_line2");

        builder.Property(e => e.ShipToCity)
            .HasColumnName("ship_to_city")
            .IsRequired();

        builder.Property(e => e.ShipToState)
            .HasColumnName("ship_to_state")
            .IsRequired();

        builder.Property(e => e.ShipToPostalCode)
            .HasColumnName("ship_to_postal_code")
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
