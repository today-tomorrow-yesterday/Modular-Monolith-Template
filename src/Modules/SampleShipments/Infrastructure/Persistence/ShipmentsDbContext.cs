using Microsoft.EntityFrameworkCore;
using Modules.SampleShipments.Domain;
using Modules.SampleShipments.Domain.OrderCache;
using Modules.SampleShipments.Domain.Shipments;
using Modules.SampleShipments.Infrastructure.Persistence.Configurations;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Infrastructure.Persistence;

namespace Modules.SampleShipments.Infrastructure.Persistence;

public sealed class ShipmentsDbContext(DbContextOptions<ShipmentsDbContext> options)
    : ModuleDbContext<ShipmentsDbContext>(options), IUnitOfWork<ISampleShipmentsModule>
{
    protected override string Schema => Schemas.Shipments;

    internal DbSet<Shipment> Shipments => Set<Shipment>();
    internal DbSet<ShipmentPackage> ShipmentPackages => Set<ShipmentPackage>();
    internal DbSet<TrackingEvent> TrackingEvents => Set<TrackingEvent>();
    internal DbSet<OrderCache> OrderCache => Set<OrderCache>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfiguration(new ShipmentConfiguration());
        modelBuilder.ApplyConfiguration(new ShipmentPackageConfiguration());
        modelBuilder.ApplyConfiguration(new TrackingEventConfiguration());
        modelBuilder.ApplyConfiguration(new OrderCacheConfiguration());
    }
}
