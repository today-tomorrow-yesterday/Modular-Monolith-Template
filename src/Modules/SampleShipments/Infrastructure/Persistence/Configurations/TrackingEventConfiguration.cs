using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Modules.SampleShipments.Domain.Shipments;

namespace Modules.SampleShipments.Infrastructure.Persistence.Configurations;

internal sealed class TrackingEventConfiguration : IEntityTypeConfiguration<TrackingEvent>
{
    public void Configure(EntityTypeBuilder<TrackingEvent> builder)
    {
        builder.ToTable("tracking_events", Schemas.Shipments);

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.ShipmentPackageId)
            .HasColumnName("shipment_package_id")
            .IsRequired();

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(e => e.Description)
            .HasColumnName("description")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(e => e.LocationCity)
            .HasColumnName("location_city")
            .HasMaxLength(100);

        builder.Property(e => e.LocationState)
            .HasColumnName("location_state")
            .HasMaxLength(100);

        builder.Property(e => e.LocationCountry)
            .HasColumnName("location_country")
            .HasMaxLength(50);

        builder.Property(e => e.OccurredAtUtc)
            .HasColumnName("occurred_at_utc")
            .IsRequired();

        builder.HasIndex(e => e.ShipmentPackageId)
            .HasDatabaseName("ix_tracking_events_shipment_package_id");
    }
}
