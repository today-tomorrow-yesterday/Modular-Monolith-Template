using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Modules.SampleShipments.Domain.Shipments;
using ModularTemplate.Infrastructure.Auditing.Configurations;

namespace Modules.SampleShipments.Infrastructure.Persistence.Configurations;

internal sealed class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
{
    public void Configure(EntityTypeBuilder<Shipment> builder)
    {
        builder.ToTable("shipments", Schemas.Shipments);

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(s => s.RefOrderId)
            .HasColumnName("ref_order_id")
            .IsRequired();

        builder.Property(s => s.Carrier)
            .HasColumnName("carrier")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(s => s.ServiceLevel)
            .HasColumnName("service_level")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(s => s.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();

        // [SensitiveData] fields — encryption applied automatically by ModuleDbContext. No HasConversion here.
        builder.Property(s => s.ShipToName)
            .HasColumnName("ship_to_name")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(s => s.ShipToAddressLine1)
            .HasColumnName("ship_to_address_line1")
            .HasMaxLength(300)
            .IsRequired();

        builder.Property(s => s.ShipToAddressLine2)
            .HasColumnName("ship_to_address_line2")
            .HasMaxLength(300);

        builder.Property(s => s.ShipToCity)
            .HasColumnName("ship_to_city")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(s => s.ShipToState)
            .HasColumnName("ship_to_state")
            .HasMaxLength(2)
            .IsRequired();

        builder.Property(s => s.ShipToPostalCode)
            .HasColumnName("ship_to_postal_code")
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(s => s.ShipToCountry)
            .HasColumnName("ship_to_country")
            .HasMaxLength(2)
            .IsRequired();

        builder.Property(s => s.EstimatedDeliveryDate)
            .HasColumnName("estimated_delivery_date");

        builder.Property(s => s.CancelledAtUtc)
            .HasColumnName("cancelled_at_utc");

        builder.HasMany(s => s.Packages)
            .WithOne()
            .HasForeignKey(p => p.ShipmentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(s => s.RefOrderId)
            .HasDatabaseName("ix_shipments_ref_order_id");

        builder.HasIndex(s => s.Status)
            .HasDatabaseName("ix_shipments_status");

        builder.ConfigureAuditProperties();
        builder.ConfigureSoftDeleteProperties();
    }
}
