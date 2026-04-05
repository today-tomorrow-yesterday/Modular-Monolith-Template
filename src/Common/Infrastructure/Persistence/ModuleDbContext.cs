using Microsoft.EntityFrameworkCore;
using ModularTemplate.Application.Persistence;
using ModularTemplate.Domain.Auditing;
using ModularTemplate.Domain.Entities;
using ModularTemplate.Infrastructure.Auditing.Configurations;
using ModularTemplate.Infrastructure.Inbox.Persistence;
using ModularTemplate.Infrastructure.Outbox.Persistence;
using ModularTemplate.Infrastructure.Security;
using System.Reflection;

namespace ModularTemplate.Infrastructure.Persistence;

/// <summary>
/// Base DbContext for all modules, providing common infrastructure configurations.
/// </summary>
public abstract class ModuleDbContext<TContext>(DbContextOptions<TContext> options)
    : DbContext(options), IUnitOfWork
    where TContext : DbContext
{
    protected abstract string Schema { get; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        // Configure ValueGeneratedNever for all Entity-derived types.
        // Guid IDs are assigned at construction time via Guid.CreateVersion7(),
        // so the database should never generate them.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(Entity).IsAssignableFrom(entityType.ClrType))
            {
                modelBuilder.Entity(entityType.ClrType)
                    .Property(nameof(Entity.Id))
                    .ValueGeneratedNever();
            }
        }

        // Outbox pattern configurations
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageConsumerConfiguration());

        // Inbox pattern configurations
        modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new InboxMessageConsumerConfiguration());

        // Audit trail configuration
        modelBuilder.ApplyConfiguration(new AuditLogConfiguration());

        // Apply Encryption to [SensitiveData] properties
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.PropertyInfo?.GetCustomAttribute<SensitiveDataAttribute>() is null)
                {
                    continue;
                }

                if (property.ClrType == typeof(string))
                {
                    property.SetValueConverter(typeof(EncryptionValueConverter));
                }
                else
                {
                    // Use generic JSON converter for other types
                    var converterType = typeof(JsonEncryptionValueConverter<>).MakeGenericType(property.ClrType);
                    property.SetValueConverter(converterType);
                }
            }
        }
    }
}
