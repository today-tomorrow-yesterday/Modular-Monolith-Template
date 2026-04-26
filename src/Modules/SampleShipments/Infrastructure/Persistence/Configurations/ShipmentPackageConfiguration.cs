using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Modules.SampleShipments.Domain.Shipments;

namespace Modules.SampleShipments.Infrastructure.Persistence.Configurations;

internal sealed class ShipmentPackageConfiguration : IEntityTypeConfiguration<ShipmentPackage>
{
    public void Configure(EntityTypeBuilder<ShipmentPackage> builder)
    {
        builder.ToTable("shipment_packages", Schemas.Shipments);

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(p => p.ShipmentId)
            .HasColumnName("shipment_id")
            .IsRequired();

        builder.Property(p => p.TrackingNumber)
            .HasColumnName("tracking_number")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(p => p.WeightLbs)
            .HasColumnName("weight_lbs")
            .HasPrecision(10, 3)
            .IsRequired();

        builder.Property(p => p.LengthIn)
            .HasColumnName("length_in")
            .HasPrecision(10, 3)
            .IsRequired();

        builder.Property(p => p.WidthIn)
            .HasColumnName("width_in")
            .HasPrecision(10, 3)
            .IsRequired();

        builder.Property(p => p.HeightIn)
            .HasColumnName("height_in")
            .HasPrecision(10, 3)
            .IsRequired();

        builder.Property(p => p.DeclaredValueUsd)
            .HasColumnName("declared_value_usd")
            .HasPrecision(18, 2);

        builder.HasMany(p => p.TrackingEvents)
            .WithOne()
            .HasForeignKey(e => e.ShipmentPackageId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(p => p.ShipmentId)
            .HasDatabaseName("ix_shipment_packages_shipment_id");

        builder.HasIndex(p => p.TrackingNumber)
            .HasDatabaseName("ix_shipment_packages_tracking_number");
    }
}
